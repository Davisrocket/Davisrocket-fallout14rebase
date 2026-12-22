// #Cythisiax Added - Modular power armour frame core: parts, docking, stats, training gate, HUD.
using System.Diagnostics.CodeAnalysis;
using Content.Shared.Alert;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mech.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Content.Shared.Vehicle;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Owns every frame, part and station event pair (see design doc section 4). Split over partial files:
/// this one (setup, public API, entry gate, pilot), Docking, Parts and Damage.
/// </summary>
public sealed partial class PowerArmorFrameSystem : EntitySystem
{
    private static readonly ProtoId<AlertPrototype> IntegrityAlert = "PowerArmorIntegrity";

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private VehicleSystem _vehicle = default!;
    [Dependency] private SharedToolSystem _tools = default!;
    [Dependency] private Content.Shared._ft14.ZLevels.Core.EntitySystems.CMUSharedZLevelsSystem _zLevels = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        InitializeDocking();
        InitializeParts();
        InitializeDamage();
        InitializePilot();
        InitializeUi();

        SubscribeLocalEvent<PowerArmorFrameComponent, ComponentStartup>(OnFrameStartup);
        SubscribeLocalEvent<PowerArmorFrameComponent, ContainerVehicleEntryAttemptEvent>(OnEntryAttempt);
        // After MechSystem, so UpdatePilot can drop the interaction relay MechSystem just gave the pilot.
        SubscribeLocalEvent<PowerArmorFrameComponent, VehicleOperatorSetEvent>(OnOperatorSet, after: new[] { typeof(MechSystem) });

        // MechSystem sets CanRun = false on an empty battery. We run after it and turn it back on,
        // so a frame with a dead core crawls (UnpoweredSpeedMultiplier) instead of freezing.
        SubscribeLocalEvent<PowerArmorFrameComponent, VehicleCanRunEvent>(OnCanRun, after: new[] { typeof(MechSystem) });
    }

    #region Public API

    /// <summary>
    /// Puts <paramref name="pilot"/> into the frame as its pilot with no doAfter, ignoring the dock and the training gate.
    /// Undocks the frame first if needed. Returns false if the frame is already piloted or the pilot cannot operate it.
    /// </summary>
    public bool TryForceBoard(EntityUid frame, EntityUid pilot)
    {
        if (!TryComp<PowerArmorFrameComponent>(frame, out var comp) || TerminatingOrDeleted(frame) || TerminatingOrDeleted(pilot))
            return false;

        if (_vehicle.HasOperator(frame))
            return false;

        if (comp.DockedStation != null)
            Undock((frame, comp));

        return _vehicle.TryEnter(frame, pilot);
    }

    /// <summary>Gets the part fitted in a slot, if any.</summary>
    public bool TryGetPart(EntityUid frame, PowerArmorPartSlot slot, [NotNullWhen(true)] out Entity<PowerArmorPartComponent>? part)
    {
        part = null;
        if (!_container.TryGetContainer(frame, PowerArmorFrameComponent.ContainerId(slot), out var container) ||
            container is not ContainerSlot { ContainedEntity: { } contained } ||
            !TryComp<PowerArmorPartComponent>(contained, out var comp))
            return false;

        part = (contained, comp);
        return true;
    }

    /// <summary>Current integrity of a part: max minus its own damage, never below zero.</summary>
    public FixedPoint2 GetIntegrity(Entity<PowerArmorPartComponent> part)
    {
        return FixedPoint2.Max(part.Comp.MaxIntegrity - _damageable.GetTotalDamage(part.Owner), FixedPoint2.Zero);
    }

    #endregion

    private void OnFrameStartup(Entity<PowerArmorFrameComponent> ent, ref ComponentStartup args)
    {
        foreach (var slot in PowerArmorFrameComponent.AllSlots)
        {
            _container.EnsureContainer<ContainerSlot>(ent.Owner, PowerArmorFrameComponent.ContainerId(slot));
        }

        // The pilot lookups log an error on anything that is not a vehicle.
        if (HasComp<Content.Shared.Vehicle.Components.VehicleComponent>(ent.Owner))
            NotifyPartsChanged(ent.Owner);
    }

    private void OnCanRun(Entity<PowerArmorFrameComponent> ent, ref VehicleCanRunEvent args)
    {
        // A truly broken mech state still blocks movement; an empty battery does not.
        if (TryComp<Content.Shared.Mech.Components.MechComponent>(ent.Owner, out var mech) &&
            mech.State == Content.Shared.Mech.MechState.Broken)
            return;

        args.CanRun = true;
    }

    /// <summary>True when entering needs power armour training (the frame or any fitted part asks for it).</summary>
    private bool NeedsTraining(Entity<PowerArmorFrameComponent> frame)
    {
        if (frame.Comp.RequiresProficiency)
            return true;

        foreach (var slot in PowerArmorFrameComponent.AllSlots)
        {
            if (TryGetPart(frame.Owner, slot, out var part) && part.Value.Comp.RequiresProficiency)
                return true;
        }

        return false;
    }

    private void OnEntryAttempt(Entity<PowerArmorFrameComponent> ent, ref ContainerVehicleEntryAttemptEvent args)
    {
        if (HasComp<PowerArmorProficiencyComponent>(args.Entering))
            return;

        if (NeedsTraining(ent))
            args.Cancelled = true;
    }

    private void OnOperatorSet(Entity<PowerArmorFrameComponent> ent, ref VehicleOperatorSetEvent args)
    {
        // Climbing in pulls the frame off its station.
        if (args.NewOperator != null && ent.Comp.DockedStation != null)
            Undock(ent);

        if (_net.IsServer && args.OldOperator is { } old)
            _alerts.ClearAlert(old, IntegrityAlert);

        UpdatePilot(ent.Owner, args.NewOperator, args.OldOperator);

        var ev = new PowerArmorPilotChangedEvent(ent.Owner, args.NewOperator, args.OldOperator);
        RaiseLocalEvent(ent.Owner, ref ev);
        PowerArmorFrameClientHooks.PilotChanged?.Invoke(ent.Owner);

        UpdateAlert(ent.Owner);
    }

    /// <summary>Raised after startup, fit, remove, break and repair. Refreshes derived state and tells listeners.</summary>
    private void NotifyPartsChanged(EntityUid frame)
    {
        if (TerminatingOrDeleted(frame))
            return;

        _movement.RefreshMovementSpeedModifiers(frame);

        var ev = new PowerArmorPartsChangedEvent(frame);
        RaiseLocalEvent(frame, ref ev);
        PowerArmorFrameClientHooks.PartsChanged?.Invoke(frame);

        UpdateAlert(frame);
    }
}
