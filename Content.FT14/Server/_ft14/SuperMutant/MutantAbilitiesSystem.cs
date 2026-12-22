// #Cythisiax Added - the server half of the mutant abilities, WAARGH, 'EADBUTT and GET 'ARD
using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Shared._ft14.Nightkin;
using Content.Shared._ft14.StealthBoy;
using Content.Shared._ft14.SuperMutant;
using Content.Shared._ft14.Warcry;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems; // #Cythisiax Added - Wizden DamageableSystem namespace
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Systems; // #Cythisiax Added - Wizden slowdown status effects
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Content.Shared.Throwing; // #Cythisiax Added - Wizden throwing replaces the EE melee launch
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.SuperMutant;

public sealed partial class MutantAbilitiesSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SatiationSystem _satiation = default!; // #Cythisiax Edited - Wizden Satiation replaces EE Hunger
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ThrowingSystem _throwing = default!; // #Cythisiax Edited - Wizden throws replace the EE melee launch
    [Dependency] private ThrownItemSystem _thrownItem = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private RotateToFaceSystem _rotateToFace = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const string BluntType = "Blunt";
    private const string WaarghSpeechVerb = "MutantWaargh";
    private const float HeadbuttHitRadius = 0.6f;
    private static readonly EntProtoId SlowdownEffect = "MutantHeadbuttMissStatusEffect"; // #Cythisiax Fixed - the generic StatusEffectSlowdown is abstract, so the stumble never applied

    // the roar and the stance only soften real hits, not hunger, poison, bleeding or healing
    private static readonly string[] CombatDamageTypes =
    {
        "Blunt", "Slash", "Piercing", "Heat", "Shock", "Cold", "Caustic",
    };

    private readonly HashSet<Entity<MutantPhysiologyComponent>> _roarTargets = new();
    private readonly HashSet<Entity<MobStateComponent>> _headbuttTargets = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MutantAbilitiesComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MutantAbilitiesComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantWaarghActionEvent>(OnWaargh);
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantHeadbuttActionEvent>(OnHeadbutt);
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantHeadbuttDoAfterEvent>(OnHeadbuttWindupDone);
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantGetArdActionEvent>(OnGetArd);
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantGetArdDoAfterEvent>(OnGetArdWindupDone);
        SubscribeLocalEvent<MutantAbilitiesComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MutantAbilitiesComponent, PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<MutantPhysiologyComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<MutantWaarghBuffComponent, MobStateChangedEvent>(OnBuffedMobStateChanged); // #Cythisiax Added - the dead lose the roar buff
        SubscribeLocalEvent<MutantAbilitiesComponent, TransformSpeakerNameEvent>(OnTransformSpeakerName); // #Cythisiax Added - Wizden chat has no verb override argument
    }

    private void OnMapInit(Entity<MutantAbilitiesComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.WaarghActionEntity, ent.Comp.WaarghAction);
        _actions.AddAction(ent.Owner, ref ent.Comp.HeadbuttActionEntity, ent.Comp.HeadbuttAction);
        _actions.AddAction(ent.Owner, ref ent.Comp.BraceActionEntity, ent.Comp.BraceAction);
    }

    private void OnShutdown(Entity<MutantAbilitiesComponent> ent, ref ComponentShutdown args)
    {
        // #Cythisiax Fixed - clean up first while the buttons still exist, and quietly since the mob may be going away
        EndEverything(ent, quiet: true);
        _actions.RemoveAction(ent.Owner, ent.Comp.WaarghActionEntity);
        _actions.RemoveAction(ent.Owner, ent.Comp.HeadbuttActionEntity);
        _actions.RemoveAction(ent.Owner, ent.Comp.BraceActionEntity);
    }

    #region WAARGH

    private void OnWaargh(Entity<MutantAbilitiesComponent> ent, ref MutantWaarghActionEvent args)
    {
        if (args.Handled)
            return;

        if (!TryPayHunger(ent.Owner, ent.Comp.ActivationHungerCost))
        {
            _popup.PopupEntity(Loc.GetString("mutant-ability-too-hungry"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;
        Decloak(ent.Owner);

        var now = _timing.CurTime;
        var expiry = now + ent.Comp.WaarghDuration;

        // the big roar, loud enough to carry past the buff range so enemies get a warning
        _audio.PlayPvs(ent.Comp.WaarghSound, ent.Owner,
            AudioParams.Default.WithVolume(6f).WithMaxDistance(ent.Comp.WaarghAudibleRange));

        // #Cythisiax Edited - Wizden's chat takes no verb override; the shout flag swaps the verb in TransformSpeakerNameEvent
        ent.Comp.Shouting = true;
        _chat.TrySendInGameICMessage(ent.Owner, Loc.GetString("mutant-waargh-shout"), InGameICChatType.Speak, false);
        ent.Comp.Shouting = false;

        // reuse the warcry ring so people can see the roar go off, it fades after a couple of seconds
        var ring = EnsureComp<ActiveWarcryComponent>(ent.Owner);
        ring.Radius = ent.Comp.WaarghRange;
        ring.Color = Color.FromHex("#6b8e23");
        ring.ExpiresAt = now + TimeSpan.FromSeconds(2);
        Dirty(ent.Owner, ring);

        _roarTargets.Clear();
        _lookup.GetEntitiesInRange(Transform(ent.Owner).Coordinates, ent.Comp.WaarghRange, _roarTargets);
        if (TryComp<MutantPhysiologyComponent>(ent.Owner, out var selfPhysiology))
            _roarTargets.Add((ent.Owner, selfPhysiology));

        foreach (var target in _roarTargets)
        {
            if (!_mobState.IsAlive(target.Owner))
                continue;

            // each roaring mutant counts once, roaring again only refreshes your own part
            var buff = EnsureComp<MutantWaarghBuffComponent>(target.Owner);
            buff.DamageFactor = ent.Comp.WaarghDamageFactor;
            buff.Contributions[ent.Owner] = expiry;

            _popup.PopupEntity(Loc.GetString("mutant-waargh-buffed"), target.Owner, target.Owner);
        }
    }

    #endregion

    #region 'EADBUTT

    private void OnHeadbutt(Entity<MutantAbilitiesComponent> ent, ref MutantHeadbuttActionEvent args)
    {
        if (args.Handled || HasComp<MutantChargingComponent>(ent.Owner))
            return;

        // #Cythisiax Fixed - can't charge while braced or while the stance is still winding up
        if (HasComp<MutantBraceComponent>(ent.Owner) || ent.Comp.BraceWindupActive)
        {
            _popup.PopupEntity(Loc.GetString("mutant-headbutt-braced"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        // #Cythisiax Fixed - pacified or otherwise not allowed to fight means no headbutt
        if (!_actionBlocker.CanAttack(ent.Owner))
            return;

        if (!CanPayHunger(ent.Owner, ent.Comp.ActivationHungerCost))
        {
            _popup.PopupEntity(Loc.GetString("mutant-ability-too-hungry"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        Decloak(ent.Owner);
        _rotateToFace.TryFaceCoordinates(ent.Owner, _transform.ToMapCoordinates(args.Target).Position);

        // stand still and wind up, moving cancels it
        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(
            EntityManager,
            ent.Owner,
            ent.Comp.HeadbuttWindup,
            new MutantHeadbuttDoAfterEvent(),
            ent.Owner)
        {
            BlockDuplicate = true,
            BreakOnMove = true,
            BreakOnDamage = false,
            NeedHand = false,
            RequireCanInteract = false,
        });

        if (!started)
            return;

        // #Cythisiax Fixed - hunger is paid when the charge actually goes off, a cancelled wind up costs nothing
        ent.Comp.PendingHeadbuttTarget = args.Target;
        args.Handled = true;

        _popup.PopupEntity(Loc.GetString("mutant-headbutt-windup", ("user", ent.Owner)), ent.Owner, PopupType.MediumCaution);
    }

    private void OnHeadbuttWindupDone(Entity<MutantAbilitiesComponent> ent, ref MutantHeadbuttDoAfterEvent args)
    {
        var target = ent.Comp.PendingHeadbuttTarget;
        ent.Comp.PendingHeadbuttTarget = null;

        if (args.Handled)
            return;

        // #Cythisiax Fixed - a wind up that was cancelled, or ends with the mutant stunned, down, strapped in, inside something,
        // braced or too hungry, gives the cooldown back and does nothing
        if (args.Cancelled || target == null || !CanStartCharge(ent))
        {
            _actions.ClearCooldown(ent.Comp.HeadbuttActionEntity);
            return;
        }

        args.Handled = true;

        if (!TryPayHunger(ent.Owner, ent.Comp.ActivationHungerCost))
        {
            _actions.ClearCooldown(ent.Comp.HeadbuttActionEntity);
            return;
        }

        var from = _transform.GetMapCoordinates(ent.Owner);
        var to = _transform.ToMapCoordinates(target.Value);
        if (from.MapId != to.MapId)
            return;

        var direction = to.Position - from.Position;
        if (direction.LengthSquared() < 0.0001f)
            return;

        direction = Vector2.Normalize(direction);
        var speed = Math.Max(0.1f, ent.Comp.HeadbuttSpeed);
        var travelTime = ent.Comp.HeadbuttMaxTravel / speed;

        Decloak(ent.Owner);

        var charging = EnsureComp<MutantChargingComponent>(ent.Owner);
        charging.Direction = direction;
        charging.EndTime = _timing.CurTime + TimeSpan.FromSeconds(travelTime + 0.2f);

        // a real slide with normal physics, walls, doors and windows stop it
        // #Cythisiax Edited - Wizden throw instead of the EE melee launch
        Launch(ent.Owner, direction, ent.Comp.HeadbuttMaxTravel, speed);
    }

    // #Cythisiax Added - checks the mutant is still in a fit state to charge when the wind up ends
    private bool CanStartCharge(Entity<MutantAbilitiesComponent> ent)
    {
        if (!_mobState.IsAlive(ent.Owner)
            || HasComp<MutantBraceComponent>(ent.Owner)
            || !_actionBlocker.CanMove(ent.Owner)
            || !_actionBlocker.CanAttack(ent.Owner)
            || _standing.IsDown(ent.Owner)
            || _container.IsEntityInContainer(ent.Owner)
            || TryComp<BuckleComponent>(ent.Owner, out var buckle) && buckle.Buckled)
            return false;

        return CanPayHunger(ent.Owner, ent.Comp.ActivationHungerCost);
    }

    private void UpdateCharging()
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MutantChargingComponent, MutantAbilitiesComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var charging, out var abilities, out var xform))
        {
            // #Cythisiax Fixed - look for someone to hit first, so slamming a wall right next to them still counts as a hit
            if (FindHeadbuttTarget(uid, xform, charging.Direction) is { } victim)
            {
                RemCompDeferred<MutantChargingComponent>(uid);
                StopLaunch(uid);
                HeadbuttHit((uid, abilities), victim, charging.Direction);
                continue;
            }

            // the slide ended without hitting anyone, so they stumble a bit
            if (!HasComp<ThrownItemComponent>(uid) || now > charging.EndTime) // #Cythisiax Edited - Wizden throw marker
            {
                RemCompDeferred<MutantChargingComponent>(uid);
                StopLaunch(uid);
                _movementMod.TryUpdateMovementSpeedModDuration(uid, SlowdownEffect, abilities.HeadbuttMissSlowTime,
                    abilities.HeadbuttMissSlow); // #Cythisiax Edited - Wizden slowdown status replaces EE TrySlowdown
            }
        }
    }

    private EntityUid? FindHeadbuttTarget(EntityUid charger, TransformComponent xform, Vector2 direction)
    {
        _headbuttTargets.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, HeadbuttHitRadius, _headbuttTargets);

        var myPos = _transform.GetWorldPosition(xform);
        EntityUid? best = null;
        var bestDistance = float.MaxValue;

        foreach (var other in _headbuttTargets)
        {
            // friends and enemies alike get in the way, only bodies on the floor don't
            if (other.Owner == charger || _mobState.IsDead(other.Owner, other.Comp) || _container.IsEntityInContainer(other.Owner))
                continue;

            // #Cythisiax Fixed - skip anyone being carried or dragged by the charger, and anyone carried on someone's back
            if (TryComp<PullableComponent>(other.Owner, out var pullable) && pullable.Puller == charger)
                continue;

            var otherXform = Transform(other.Owner);
            if (HasComp<MobStateComponent>(otherXform.ParentUid))
                continue;

            // #Cythisiax Fixed - only people in front of the charge, not someone standing behind when it starts
            var offset = _transform.GetWorldPosition(otherXform) - myPos;
            if (offset.LengthSquared() > 0.0001f && Vector2.Dot(offset, direction) <= 0f)
                continue;

            // #Cythisiax Fixed - pacified mutants can't hurt anyone with it
            if (!_actionBlocker.CanAttack(charger, other.Owner))
                continue;

            var distance = offset.LengthSquared();
            if (distance >= bestDistance)
                continue;

            best = other.Owner;
            bestDistance = distance;
        }

        return best;
    }

    private void HeadbuttHit(Entity<MutantAbilitiesComponent> ent, EntityUid victim, Vector2 direction)
    {
        // low fixed damage that ignores whatever they are holding, only the mutant melee boost applies once
        var multiplier = TryComp<MutantPhysiologyComponent>(ent.Owner, out var physiology) ? physiology.MeleeMultiplier : 1f;
        if (_prototype.TryIndex<DamageTypePrototype>(BluntType, out var blunt))
        {
            var damage = new DamageSpecifier(blunt, FixedPoint2.New(ent.Comp.HeadbuttDamage * multiplier));
            _damageable.TryChangeDamage(victim, damage, origin: ent.Owner);
        }

        _popup.PopupEntity(Loc.GetString("mutant-headbutt-hit", ("user", ent.Owner), ("target", victim)), victim, PopupType.MediumCaution);

        // knock them back one tile, no stun and no knockdown. someone just knocked back can't be bounced again for a bit
        var now = _timing.CurTime;
        if (TryComp<MutantHeadbuttImmuneComponent>(victim, out var immune) && immune.EndTime > now)
            return;

        // #Cythisiax Fixed - bolted down or strapped in people don't get shoved
        if (Transform(victim).Anchored || TryComp<BuckleComponent>(victim, out var buckle) && buckle.Buckled)
            return;

        var speed = Math.Max(0.1f, ent.Comp.HeadbuttSpeed);
        Launch(victim, direction, ent.Comp.HeadbuttKnockback, speed); // #Cythisiax Edited - Wizden throw

        immune = EnsureComp<MutantHeadbuttImmuneComponent>(victim);
        immune.EndTime = now + ent.Comp.HeadbuttKnockbackImmunity;
    }

    #endregion

    #region GET 'ARD

    private void OnGetArd(Entity<MutantAbilitiesComponent> ent, ref MutantGetArdActionEvent args)
    {
        if (args.Handled)
            return;

        // letting go is always free
        if (HasComp<MutantBraceComponent>(ent.Owner))
        {
            args.Handled = true;
            EndBrace(ent);
            return;
        }

        // #Cythisiax Fixed - no bracing mid charge or while the headbutt is still winding up
        if (HasComp<MutantChargingComponent>(ent.Owner) || ent.Comp.PendingHeadbuttTarget != null || ent.Comp.BraceWindupActive)
            return;

        if (!CanPayHunger(ent.Owner, ent.Comp.ActivationHungerCost))
        {
            _popup.PopupEntity(Loc.GetString("mutant-ability-too-hungry"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        Decloak(ent.Owner);

        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(
            EntityManager,
            ent.Owner,
            ent.Comp.BraceWindup,
            new MutantGetArdDoAfterEvent(),
            ent.Owner)
        {
            BlockDuplicate = true,
            BreakOnMove = false,
            BreakOnDamage = false,
            NeedHand = false,
            RequireCanInteract = false,
        });

        if (!started)
            return;

        // #Cythisiax Fixed - hunger is paid when the stance actually lands
        ent.Comp.BraceWindupActive = true;
        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("mutant-getard-windup", ("user", ent.Owner)), ent.Owner, PopupType.Medium);
    }

    private void OnGetArdWindupDone(Entity<MutantAbilitiesComponent> ent, ref MutantGetArdDoAfterEvent args)
    {
        ent.Comp.BraceWindupActive = false;

        // #Cythisiax Fixed - no stance if they got killed, charged, put in something or can't pay by the time it lands
        if (args.Cancelled || args.Handled || !_mobState.IsAlive(ent.Owner)
            || HasComp<MutantChargingComponent>(ent.Owner) || _container.IsEntityInContainer(ent.Owner))
            return;

        args.Handled = true;

        if (!TryPayHunger(ent.Owner, ent.Comp.ActivationHungerCost))
        {
            _popup.PopupEntity(Loc.GetString("mutant-ability-too-hungry"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        var brace = EnsureComp<MutantBraceComponent>(ent.Owner);
        brace.WalkFactor = ent.Comp.BraceWalkFactor;
        brace.DamageFactor = ent.Comp.BraceDamageFactor;
        brace.NextUpkeep = _timing.CurTime + ent.Comp.BraceUpkeepInterval;
        Dirty(ent.Owner, brace);

        _actions.SetToggled(ent.Comp.BraceActionEntity, true);
        _chat.TrySendInGameICMessage(ent.Owner, Loc.GetString("mutant-getard-emote"), InGameICChatType.Emote,
            ChatTransmitRange.Normal, ignoreActionBlocker: true);
    }

    private void UpdateBraces()
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MutantBraceComponent, MutantAbilitiesComponent>();
        while (query.MoveNext(out var uid, out var brace, out var abilities))
        {
            // no cloaking while braced
            Decloak(uid);

            if (now < brace.NextUpkeep)
                continue;

            if (!TryPayHunger(uid, abilities.BraceUpkeepCost))
            {
                _popup.PopupEntity(Loc.GetString("mutant-getard-too-hungry"), uid, uid, PopupType.SmallCaution);
                EndBrace((uid, abilities));
                continue;
            }

            brace.NextUpkeep = now + abilities.BraceUpkeepInterval;
        }
    }

    private void EndBrace(Entity<MutantAbilitiesComponent> ent, bool quiet = false)
    {
        // #Cythisiax Fixed - always switch the button off, even if the stance was already gone
        _actions.SetToggled(ent.Comp.BraceActionEntity, false);

        if (!RemComp<MutantBraceComponent>(ent.Owner) || quiet)
            return;

        _popup.PopupEntity(Loc.GetString("mutant-getard-end"), ent.Owner, ent.Owner);
    }

    #endregion

    #region Shared rules

    private void OnDamageModify(Entity<MutantPhysiologyComponent> ent, ref DamageModifyEvent args)
    {
        var factor = 1f;

        if (TryComp<MutantWaarghBuffComponent>(ent.Owner, out var waargh))
        {
            var now = _timing.CurTime;
            foreach (var expiry in waargh.Contributions.Values)
            {
                if (expiry > now)
                    factor *= waargh.DamageFactor;
            }
        }

        if (TryComp<MutantBraceComponent>(ent.Owner, out var brace))
            factor *= brace.DamageFactor;

        if (factor >= 1f)
            return;

        // stacking roars and the stance never cut more than the cap
        var minimum = TryComp<MutantAbilitiesComponent>(ent.Owner, out var abilities) ? abilities.MinimumDamageFactor : 0.70f;
        factor = Math.Max(factor, minimum);

        var damage = new DamageSpecifier(args.Damage);
        var changed = false;
        foreach (var type in CombatDamageTypes)
        {
            if (!damage.DamageDict.TryGetValue(type, out var amount) || amount <= FixedPoint2.Zero)
                continue;

            damage.DamageDict[type] = amount * factor;
            changed = true;
        }

        if (changed)
            args.Damage = damage;
    }

    private void OnMobStateChanged(Entity<MutantAbilitiesComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            EndEverything(ent);
    }

    private void OnPlayerDetached(Entity<MutantAbilitiesComponent> ent, ref PlayerDetachedEvent args)
    {
        EndEverything(ent);
    }

    private void EndEverything(Entity<MutantAbilitiesComponent> ent, bool quiet = false)
    {
        ent.Comp.PendingHeadbuttTarget = null;
        ent.Comp.BraceWindupActive = false;
        EndBrace(ent, quiet);

        if (RemComp<MutantChargingComponent>(ent.Owner))
            StopLaunch(ent.Owner);

        // #Cythisiax Fixed - a roar ends with its caster, everyone they buffed loses that part straight away
        var query = EntityQueryEnumerator<MutantWaarghBuffComponent>();
        while (query.MoveNext(out var uid, out var buff))
        {
            if (buff.Contributions.Remove(ent.Owner) && buff.Contributions.Count == 0)
                RemCompDeferred<MutantWaarghBuffComponent>(uid);
        }
    }

    // #Cythisiax Added - anyone who drops loses the roar buff, so a quick revive doesn't keep it
    private void OnBuffedMobStateChanged(Entity<MutantWaarghBuffComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            RemCompDeferred<MutantWaarghBuffComponent>(ent.Owner);
    }

    /// <summary>
    /// Nightkin drop their cloak before any ability goes off.
    /// </summary>
    private void Decloak(EntityUid uid)
    {
        if (!HasComp<NightkinPassiveStealthComponent>(uid) || !HasComp<StealthBoyActiveComponent>(uid))
            return;

        // the implant's own toggle turns it off when it is already running
        RaiseLocalEvent(uid, new ToggleNightkinStealthActionEvent());
    }

    // #Cythisiax Edited - Wizden Satiation: costs are a share of the hunger maximum, as the fork's share of Overfed
    private bool CanPayHunger(EntityUid uid, float fraction)
    {
        if (!TryComp<SatiationComponent>(uid, out var satiation)
            || _satiation.GetValueOrNull((uid, satiation), SatiationSystem.Hunger) is not { } current
            || _satiation.GetMaximumValue((uid, satiation), SatiationSystem.Hunger) is not { } max)
            return true;

        return current >= max * fraction;
    }

    private bool TryPayHunger(EntityUid uid, float fraction)
    {
        if (!TryComp<SatiationComponent>(uid, out var satiation)
            || _satiation.GetValueOrNull((uid, satiation), SatiationSystem.Hunger) is not { } current
            || _satiation.GetMaximumValue((uid, satiation), SatiationSystem.Hunger) is not { } max)
            return true;

        var cost = max * fraction;
        if (current < cost)
            return false;

        _satiation.ModifyValue((uid, satiation), SatiationSystem.Hunger, -cost);
        return true;
    }

    // #Cythisiax Added - throw helpers on Wizden's ThrowingSystem: no spin, sound or recoil, just the slide
    private void Launch(EntityUid uid, Vector2 direction, float distance, float speed)
    {
        _throwing.TryThrow(uid, Vector2.Normalize(direction) * distance, speed, pushbackRatio: 0f,
            recoil: false, animated: false, playSound: false, doSpin: false);
    }

    private void StopLaunch(EntityUid uid)
    {
        if (TryComp<ThrownItemComponent>(uid, out var thrown))
            _thrownItem.StopThrow(uid, thrown);
    }

    // #Cythisiax Added - the WAARGH line uses the big bold mutant verb
    private void OnTransformSpeakerName(Entity<MutantAbilitiesComponent> ent, ref TransformSpeakerNameEvent args)
    {
        if (ent.Comp.Shouting)
            args.SpeechVerb = WaarghSpeechVerb;
    }

    #endregion

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateCharging();
        UpdateBraces();
        UpdateWaarghBuffs();
        UpdateHeadbuttImmunity();
    }

    // #Cythisiax Added - take the knockback immunity off once it runs out
    private void UpdateHeadbuttImmunity()
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MutantHeadbuttImmuneComponent>();
        while (query.MoveNext(out var uid, out var immune))
        {
            if (immune.EndTime <= now)
                RemCompDeferred<MutantHeadbuttImmuneComponent>(uid);
        }
    }

    private void UpdateWaarghBuffs()
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MutantWaarghBuffComponent>();
        while (query.MoveNext(out var uid, out var buff))
        {
            var expired = new List<EntityUid>();
            foreach (var (caster, expiry) in buff.Contributions)
            {
                if (expiry <= now)
                    expired.Add(caster);
            }

            foreach (var caster in expired)
            {
                buff.Contributions.Remove(caster);
            }

            if (buff.Contributions.Count == 0)
                RemCompDeferred<MutantWaarghBuffComponent>(uid);
        }
    }
}
