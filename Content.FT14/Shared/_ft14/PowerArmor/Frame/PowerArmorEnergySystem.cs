// #Cythisiax Added - Power armour frame: fusion core drain, powered flag, core slot lock, pilot warnings.
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Drains the fusion core while a frame is piloted and keeps <see cref="PowerArmorFrameComponent.Powered"/> right.
/// This is the one subscriber of the frame's parts changed and pilot changed events. It calls the helmet and climate
/// systems directly instead of those subscribing as well. All state changes happen on the server only.
/// </summary>
public sealed partial class PowerArmorEnergySystem : EntitySystem
{
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private VehicleSystem _vehicle = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PowerArmorHelmetSystem _helmet = default!;
    [Dependency] private PowerArmorClimateSystem _climate = default!;

    private const float LowFraction = 0.25f;
    private const float CriticalFraction = 0.10f;

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextTick;
    private TimeSpan _lastTick;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PowerArmorFrameComponent, PowerArmorPartsChangedEvent>(OnPartsChanged);
        SubscribeLocalEvent<PowerArmorFrameComponent, PowerArmorPilotChangedEvent>(OnPilotChanged);
        SubscribeLocalEvent<PowerArmorFrameComponent, PowerCellChangedEvent>(OnCellChanged);
        SubscribeLocalEvent<PowerArmorFrameComponent, PowerCellSlotEmptyEvent>(OnSlotEmpty);
        SubscribeLocalEvent<PowerArmorFrameComponent, ItemSlotInsertAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<PowerArmorFrameComponent, ItemSlotEjectAttemptEvent>(OnEjectAttempt);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        if (now < _nextTick)
            return;

        // Seconds since the last tick, capped so a long server hitch does not empty a core in one go.
        var dt = _lastTick == TimeSpan.Zero ? 1f : (float) Math.Min((now - _lastTick).TotalSeconds, 5.0);
        _lastTick = now;
        _nextTick = now + TickInterval;

        var query = EntityQueryEnumerator<PowerArmorFrameComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (Paused(uid))
                continue;

            Tick(new Entity<PowerArmorFrameComponent>(uid, comp), dt);
        }
    }

    private void Tick(Entity<PowerArmorFrameComponent> ent, float dt)
    {
        var pilot = _vehicle.GetOperatorOrNull(ent.Owner);

        // A core left in a coreless frame is not drained.
        if (!ent.Comp.Coreless && pilot != null && _powerCell.TryGetBatteryFromSlot(ent.Owner, out var battery))
        {
            var rate = ent.Comp.BaseDrawRate
                       + (ent.Comp.LightOn ? ent.Comp.LightDrawRate : 0f)
                       + (ent.Comp.ClimateOn ? ent.Comp.ClimateDrawRate : 0f);
            var cost = rate * dt;

            if (!_powerCell.TryUseCharge(ent.Owner, cost))
            {
                // Not enough for a full tick: take what is left so the core really reads empty.
                var left = _battery.GetCharge(battery.Value.AsNullable());
                if (left > 0f)
                    _powerCell.TryUseCharge(ent.Owner, left);
            }
        }

        Refresh(ent, pilot);
    }

    /// <summary>
    /// Finds the fitted part in a slot, but only if it is not broken.
    /// </summary>
    public bool TryGetIntactPart(EntityUid frame, PowerArmorPartSlot slot, out Entity<PowerArmorPartComponent> part)
    {
        part = default;

        if (!_container.TryGetContainer(frame, PowerArmorFrameComponent.ContainerId(slot), out var container))
            return false;

        foreach (var contained in container.ContainedEntities)
        {
            if (!TryComp<PowerArmorPartComponent>(contained, out var comp) || comp.Broken)
                continue;

            part = (contained, comp);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Reads the core, updates <see cref="PowerArmorFrameComponent.Powered"/> and shows low charge warnings to the pilot.
    /// </summary>
    private void Refresh(Entity<PowerArmorFrameComponent> ent, EntityUid? pilot)
    {
        if (_net.IsClient)
            return;

        if (ent.Comp.Coreless)
        {
            SetPowered(ent, true, pilot);
            return;
        }

        var hasCore = false;
        var charge = 0f;
        var max = 0f;

        if (_powerCell.TryGetBatteryFromSlot(ent.Owner, out var battery))
        {
            hasCore = true;
            (charge, max) = _battery.GetCharge(battery.Value.Owner);
        }

        var powered = hasCore && charge > 0f;
        SetPowered(ent, powered, pilot);

        var level = 3;
        if (powered)
        {
            var fraction = max > 0f ? charge / max : 0f;
            level = fraction <= CriticalFraction ? 2 : fraction <= LowFraction ? 1 : 0;
        }

        var state = EnsureComp<PowerArmorEnergyStateComponent>(ent.Owner);
        if (level > state.WarnLevel && pilot is { } user)
        {
            var message = level switch
            {
                1 => "pa-energy-low",
                2 => "pa-energy-critical",
                _ => hasCore ? "pa-energy-empty" : "pa-energy-no-core",
            };
            _popup.PopupEntity(Loc.GetString(message), ent.Owner, user);
        }

        state.WarnLevel = level;
    }

    private void SetPowered(Entity<PowerArmorFrameComponent> ent, bool powered, EntityUid? pilot)
    {
        if (ent.Comp.Powered == powered)
            return;

        ent.Comp.Powered = powered;
        Dirty(ent.Owner, ent.Comp);
        _movement.RefreshMovementSpeedModifiers(ent.Owner);

        if (powered)
            return;

        // No power: lamp and climate control go dark.
        _helmet.TurnLightOff(ent);
        _climate.SetClimate(ent, false);
    }

    private void OnPartsChanged(EntityUid uid, PowerArmorFrameComponent comp, ref PowerArmorPartsChangedEvent args)
    {
        if (_net.IsClient)
            return;

        var ent = new Entity<PowerArmorFrameComponent>(uid, comp);
        var pilot = _vehicle.GetOperatorOrNull(uid);
        _helmet.Refresh(ent, pilot);
        _climate.Refresh(ent, pilot);
        Refresh(ent, pilot);
    }

    private void OnPilotChanged(EntityUid uid, PowerArmorFrameComponent comp, ref PowerArmorPilotChangedEvent args)
    {
        if (_net.IsClient)
            return;

        var ent = new Entity<PowerArmorFrameComponent>(uid, comp);

        // Lamp and climate go off whenever the seat changes hands, and the old pilot loses the actions.
        _helmet.TurnLightOff(ent);
        _climate.SetClimate(ent, false);

        if (args.OldPilot is { } old)
        {
            _helmet.Revoke(ent, old);
            _climate.Revoke(ent, old);
            if (!TerminatingOrDeleted(old))
                RemComp<PowerArmorPilotActionsComponent>(old);
        }

        // Entering with a low core gives the matching warning straight away.
        EnsureComp<PowerArmorEnergyStateComponent>(uid).WarnLevel = 0;

        if (args.NewPilot is { } pilot)
        {
            _helmet.Refresh(ent, pilot);
            _climate.Refresh(ent, pilot);
        }

        Refresh(ent, args.NewPilot);
    }

    private void OnCellChanged(EntityUid uid, PowerArmorFrameComponent comp, ref PowerCellChangedEvent args)
    {
        if (_net.IsClient)
            return;

        Refresh(new Entity<PowerArmorFrameComponent>(uid, comp), _vehicle.GetOperatorOrNull(uid));
    }

    private void OnSlotEmpty(EntityUid uid, PowerArmorFrameComponent comp, ref PowerCellSlotEmptyEvent args)
    {
        if (_net.IsClient)
            return;

        Refresh(new Entity<PowerArmorFrameComponent>(uid, comp), _vehicle.GetOperatorOrNull(uid));
    }

    private void OnInsertAttempt(EntityUid uid, PowerArmorFrameComponent comp, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Cancelled || !IsCoreSlot(uid, args.Slot))
            return;

        // Coreless frames take no core; one already inside can still be taken out.
        if (!comp.Coreless && !_vehicle.HasOperator(uid))
            return;

        args.Cancelled = true;
        if (args.User is { } user)
            _popup.PopupClient(Loc.GetString(comp.Coreless ? "pa-energy-core-unneeded" : "pa-energy-core-locked"), uid, user);
    }

    private void OnEjectAttempt(EntityUid uid, PowerArmorFrameComponent comp, ref ItemSlotEjectAttemptEvent args)
    {
        if (args.Cancelled || !IsCoreSlot(uid, args.Slot) || !_vehicle.HasOperator(uid))
            return;

        args.Cancelled = true;
        if (args.User is { } user)
            _popup.PopupClient(Loc.GetString("pa-energy-core-locked"), uid, user);
    }

    private bool IsCoreSlot(EntityUid frame, ItemSlot slot)
    {
        return _itemSlots.TryGetSlot(frame, PowerArmorFrameComponent.CoreSlot, out var coreSlot) && coreSlot == slot;
    }
}
