// #Cythisiax Added - watches the Sentry Bot fusion core, warns the pilot when low and flags it empty
using Content.Server.Power.EntitySystems;
using Content.Shared._ft14.Robot;
using Content.Shared._ft14.Robot.SentryBot.Fuel;
using Content.Shared.Movement.Systems;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Server._ft14.Robot.SentryBot.Fuel;

public sealed partial class SentryBotFuelSystem : EntitySystem
{
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private BatterySystem _battery = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private Robust.Shared.Timing.IGameTiming _timing = default!;
    [Dependency] private SentryBotFuelBlockSystem _block = default!; // #Cythisiax Added - shared offline check

    public override void Initialize()
    {
        base.Initialize();

        // #Cythisiax Edited - Wizden batteries drain lazily and only raise events on insert/eject or a direct
        // charge change, so a slow poll in Update catches the passive PowerCellDraw drain.
        SubscribeLocalEvent<SentryBotFuelComponent, PowerCellChangedEvent>(OnCellChanged);
        SubscribeLocalEvent<SentryBotFuelComponent, PowerCellSlotEmptyEvent>(OnSlotEmpty);
        SubscribeLocalEvent<SentryBotFuelComponent, GunShotEvent>(OnGunShot);
        SubscribeLocalEvent<SentryBotFuelComponent, SentryBotMissileLaunchEvent>(OnMissileLaunch);
    }

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private TimeSpan _nextPoll;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextPoll)
            return;

        _nextPoll = _timing.CurTime + PollInterval;
        var query = EntityQueryEnumerator<SentryBotFuelComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Refresh(uid, comp);
        }
    }

    private void OnCellChanged(EntityUid uid, SentryBotFuelComponent comp, ref PowerCellChangedEvent args)
    {
        Refresh(uid, comp);
    }

    private void OnSlotEmpty(EntityUid uid, SentryBotFuelComponent comp, ref PowerCellSlotEmptyEvent args)
    {
        Refresh(uid, comp);
    }

    private void OnGunShot(EntityUid uid, SentryBotFuelComponent comp, ref GunShotEvent args)
    {
        Spend(uid, comp, comp.ChargePerShot);
    }

    private void OnMissileLaunch(EntityUid uid, SentryBotFuelComponent comp, SentryBotMissileLaunchEvent args)
    {
        // Best effort only, the missile system itself also refuses when empty.
        // The charge is taken when the missile actually leaves, see SpendMissile.
        // #Cythisiax Removed - no longer marks the press handled, that burned the cooldown. The launcher refuses on its own
        // if (_block.IsOffline(uid, comp))
        //     args.Handled = true;
    }

    // #Cythisiax Added - lets the missile launcher ask if the core is gone, true when the bot has no usable core
    /// <summary>
    /// True when the bot has no fusion core it can use, either drained or pulled out of the slot.
    /// </summary>
    public bool IsOffline(EntityUid uid)
    {
        return TryComp<SentryBotFuelComponent>(uid, out var comp) && _block.IsOffline(uid, comp);
    }

    /// <summary>
    /// Takes the missile's share of the core, called by the launcher when a missile actually fires.
    /// </summary>
    public void SpendMissile(EntityUid uid)
    {
        if (TryComp<SentryBotFuelComponent>(uid, out var comp))
            Spend(uid, comp, comp.ChargePerMissile);
    }

    private void Spend(EntityUid uid, SentryBotFuelComponent comp, float amount)
    {
        if (amount <= 0f || _block.IsOffline(uid, comp)) // #Cythisiax Edited - uses the slot aware check
            return;

        if (!_powerCell.TryGetBatteryFromSlot(uid, out var cell))
            return;

        _battery.UseCharge(cell.Value.AsNullable(), amount); // #Cythisiax Edited - Wizden battery API
    }

    /// <summary>
    /// Works out how full the core is and updates the empty flag and warnings.
    /// </summary>
    private void Refresh(EntityUid uid, SentryBotFuelComponent comp)
    {
        var empty = true;
        var fraction = 0f;

        if (_powerCell.TryGetBatteryFromSlot(uid, out var cell))
        {
            // #Cythisiax Edited - Wizden batteries charge lazily, read through the battery system
            var (charge, max) = _battery.GetCharge(cell.Value.Owner);
            fraction = max > 0f ? charge / max : 0f;
            empty = charge < comp.EmptyBelow;
        }

        if (empty != comp.Empty)
        {
            comp.Empty = empty;
            Dirty(uid, comp);
            _speed.RefreshMovementSpeedModifiers(uid);

            if (empty)
            {
                _popup.PopupEntity(Loc.GetString("sentrybot-fuel-empty"), uid, uid, PopupType.LargeCaution);
                comp.LowWarned = true;
            }
        }

        if (empty)
            return;

        if (fraction <= comp.LowFraction)
        {
            if (!comp.LowWarned)
            {
                comp.LowWarned = true;
                _popup.PopupEntity(Loc.GetString("sentrybot-fuel-low"), uid, uid, PopupType.MediumCaution);
            }
        }
        else if (fraction > comp.LowFraction + 0.05f)
        {
            // A fresh core went in, so the warning can show again later.
            comp.LowWarned = false;
        }
    }
}
