// #Misfits Add - Shared Nightkin passive Stealth Boy implant behavior.
using Content.Shared._ft14.StealthBoy;
using Content.Shared._ft14.Radiation.Components;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems; // #Cythisiax Added - Wizden DamageableSystem namespace
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems; // #Cythisiax Added - Wizden Satiation
using Content.Shared.Popups;
using Content.Shared.Stealth.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Wieldable;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Nightkin;

public abstract partial class SharedNightkinStealthSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SatiationSystem _satiation = default!; // #Cythisiax Added

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NightkinPassiveStealthComponent, GetSatiationRateMultiplierEvent>(OnGetSatiationRate); // #Cythisiax Added
        SubscribeLocalEvent<NightkinPassiveStealthComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<NightkinPassiveStealthComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<NightkinPassiveStealthComponent, ToggleNightkinStealthActionEvent>(OnToggleAction);
        // cooldown starts when the cloak fully ends, catches crit/forced decloak too
        SubscribeLocalEvent<NightkinPassiveStealthComponent, StealthBoyCloakEndedEvent>(OnCloakEnded);
    }

    private void OnMapInit(Entity<NightkinPassiveStealthComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnShutdown(Entity<NightkinPassiveStealthComponent> ent, ref ComponentShutdown args)
    {
        // don't strand the raised hunger rate if the implant is removed mid-cloak
        RestoreCloakHunger(ent.Owner, ent.Comp);
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
    }

    private void OnToggleAction(Entity<NightkinPassiveStealthComponent> ent, ref ToggleNightkinStealthActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (TryComp<StealthBoyActiveComponent>(ent.Owner, out var active))
        {
            DeactivateNightkinStealth(ent.Owner, ent.Comp, active);
            return;
        }

        // only gate turning it ON, decloaking is always allowed
        if (_timing.CurTime < ent.Comp.CooldownEndTime)
        {
            if (_net.IsServer)
            {
                var remaining = (int) Math.Ceiling((ent.Comp.CooldownEndTime - _timing.CurTime).TotalSeconds);
                _popup.PopupEntity($"Your Stealth Boy implant is still recharging ({remaining}s).", ent.Owner, ent.Owner);
            }
            return;
        }

        if (HasComp<StealthComponent>(ent.Owner))
        {
            if (_net.IsServer)
                _popup.PopupEntity("You are already cloaked.", ent.Owner, ent.Owner);
            return;
        }

        ActivateNightkinStealth(ent.Owner, ent.Comp);
        ApplyCloakHunger(ent.Owner, ent.Comp);
    }

    private void OnCloakEnded(Entity<NightkinPassiveStealthComponent> ent, ref StealthBoyCloakEndedEvent args)
    {
        ent.Comp.CooldownEndTime = _timing.CurTime + ent.Comp.Cooldown;
        RestoreCloakHunger(ent.Owner, ent.Comp);
        Dirty(ent.Owner, ent.Comp);
        // put it on the action too so the button shows the countdown
        _actions.SetCooldown(ent.Comp.ActionEntity, ent.Comp.Cooldown);
    }

    // staying cloaked drains hunger faster.
    // #Cythisiax Edited - Wizden Satiation: the cloak scales the hunger rate through GetSatiationRateMultiplierEvent
    // instead of editing EE HungerComponent decay rates. A zero change makes Satiation recompute the rate now.
    private void ApplyCloakHunger(EntityUid uid, NightkinPassiveStealthComponent comp)
    {
        if (comp.HungerBumped || comp.CloakHungerMultiplier == 1f)
            return;

        comp.HungerBumped = true;
        RefreshHungerRate(uid);
    }

    private void RestoreCloakHunger(EntityUid uid, NightkinPassiveStealthComponent comp)
    {
        if (!comp.HungerBumped)
            return;

        comp.HungerBumped = false;
        RefreshHungerRate(uid);
    }

    private void RefreshHungerRate(EntityUid uid)
    {
        if (TryComp<SatiationComponent>(uid, out var satiation))
            _satiation.ModifyValue((uid, satiation), SatiationSystem.Hunger, 0f);
    }

    private void OnGetSatiationRate(Entity<NightkinPassiveStealthComponent> ent, ref GetSatiationRateMultiplierEvent args)
    {
        if (ent.Comp.HungerBumped && args.SatiationType == SatiationSystem.Hunger)
            args.Multiplier *= ent.Comp.CloakHungerMultiplier;
    }

    protected abstract void ActivateNightkinStealth(EntityUid uid, NightkinPassiveStealthComponent component);

    protected abstract void DeactivateNightkinStealth(
        EntityUid uid,
        NightkinPassiveStealthComponent component,
        StealthBoyActiveComponent active);
}

// Flat regen that only runs while the mob is soaking rads. Heals every damage
// type it currently has, so unlike RadiationHealing it isn't limited to physical.
public sealed partial class RadiationRegenSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<RadiationRegenComponent, RadiationHealingComponent, DamageableComponent>();
        while (query.MoveNext(out var uid, out var regen, out var rad, out var damage))
        {
            if (regen.NextHeal > now)
                continue;

            // tick once a second - FixedPoint2 only has 2 decimals, per-frame amounts round badly
            regen.NextHeal = now + TimeSpan.FromSeconds(1);

            // #Cythisiax Edited - Wizden DamageableComponent is access-restricted; read through the system API
            if (rad.CurrentExposure <= 0f || _damageable.GetTotalDamage((uid, damage)) <= FixedPoint2.Zero)
                continue;

            var heal = FixedPoint2.New(-regen.HealPerSecond);
            var spec = new DamageSpecifier();
            foreach (var (type, amount) in _damageable.GetAllDamage((uid, damage)).DamageDict)
            {
                if (amount > FixedPoint2.Zero)
                    spec.DamageDict[type] = heal;
            }

            if (spec.DamageDict.Count > 0)
                _damageable.TryChangeDamage((uid, damage), spec, true, false); // #Cythisiax Edited - Wizden signature
        }
    }
}

// Applies GunHandlingModifierComponent to whatever gun the mob is holding.
// NOTE: has to be a directed subscription on the gun - RefreshModifiers raises
// the event directed with broadcast off, broadcast handlers never see it.
// Runs after WieldableSystem so we scale the post-wield-bonus spread. Scaling
// the base instead sends wielded rifles negative (base * 0.35 - flat wield
// bonus < 0) which inverts the clamp and sprays bullets everywhere.
// #Cythisiax Edited - Wizden's WieldableSystem is split into Server/Client subclasses and event ordering is keyed on
// the concrete type, so each side passes its own WieldableSystem type in.
public abstract partial class SharedGunHandlingModifierSystem : EntitySystem
{
    protected abstract Type WieldableSystemType { get; }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GunComponent, GunRefreshModifiersEvent>(OnGunRefreshModifiers,
            after: [WieldableSystemType]);
    }

    private void OnGunRefreshModifiers(Entity<GunComponent> gun, ref GunRefreshModifiersEvent args)
    {
        var holder = Transform(gun.Owner).ParentUid;

        // #Cythisiax Added - mutant rebalance, mutants start a bit wider but the recoil barely grows on them
        if (TryComp<Content.Shared._ft14.SuperMutant.MutantPhysiologyComponent>(holder, out var mutant))
        {
            var mMin = Math.Max(0, (double) args.MinAngle * mutant.BaseSpreadMultiplier);
            var mMax = Math.Max(mMin, (double) args.MaxAngle * mutant.BaseSpreadMultiplier);
            var mInc = Math.Max(0, (double) args.AngleIncrease * mutant.SpreadGrowthMultiplier);
            args.MinAngle = new Angle(mMin);
            args.MaxAngle = new Angle(mMax);
            args.AngleIncrease = new Angle(mInc);
        }

        if (!TryComp<GunHandlingModifierComponent>(holder, out var handling))
            return;

        var min = Math.Max(0, (double) args.MinAngle * handling.SpreadMultiplier);
        var max = Math.Max(min, (double) args.MaxAngle * handling.SpreadMultiplier);
        var inc = Math.Max(0, (double) args.AngleIncrease * handling.SpreadMultiplier);

        args.MinAngle = new Angle(min);
        args.MaxAngle = new Angle(max);
        args.AngleIncrease = new Angle(inc);
        args.CameraRecoilScalar *= handling.RecoilMultiplier;

        if (args.FireRate > 0f)
            args.FireRate *= handling.FireRateMultiplier;
    }
}
