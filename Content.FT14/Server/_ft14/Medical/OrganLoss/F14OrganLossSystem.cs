// #Cythisiax Added - losing an organ on Wizden nubody, reworked from the fork's Shitmed HeartSystem, DelayedDeath,
// DebrainedSystem and EyesSystem. AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Server._ft14.Atmos.EntitySystems;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared._ft14.Medical.OrganLoss;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Medical.OrganLoss;

/// <summary>
/// What taking the heart, brain or eyes out of a living body does to it.
/// </summary>
/// <remarks>
/// Organ events only note which body changed. The body is looked at on the next update, so an organ swapped in place
/// (remove then insert in one tick) leaves no trace, and a body that is being gibbed or deleted gets nothing.
/// Missing lungs, stomach and liver need nothing here: Wizden already suffocates a body without lungs, stops one without
/// a stomach from eating and skips the liver's metabolism stage.
/// </remarks>
public sealed partial class F14OrganLossSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private InternalsSystem _internals = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    private static readonly ProtoId<OrganCategoryPrototype> Heart = "Heart";
    private static readonly ProtoId<OrganCategoryPrototype> Brain = "Brain";
    private static readonly ProtoId<OrganCategoryPrototype> Eyes = "Eyes";
    private static readonly ProtoId<DamageTypePrototype> Bloodloss = "Bloodloss";

    private const float DeathDamage = 150f;

    // Live deals 4.5 times suffocation damage to the brainless. The respirator deals the first 1, we add the rest.
    private const float ExtraSuffocation = 3.5f;

    private readonly Dictionary<EntityUid, Change> _changed = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OrganComponent, OrganGotRemovedEvent>(OnOrganRemoved);
        SubscribeLocalEvent<OrganComponent, OrganGotInsertedEvent>(OnOrganInserted);

        SubscribeLocalEvent<F14DebrainedComponent, SpeakAttemptEvent>(OnSpeakAttempt);
        SubscribeLocalEvent<F14DebrainedComponent, StandAttemptEvent>(OnStandAttempt);
        SubscribeLocalEvent<F14DebrainedComponent, StandUpAttemptEvent>(OnStandUpAttempt);
        SubscribeLocalEvent<F14DebrainedComponent, InhaleLocationEvent>(OnInhale,
            after: [typeof(InternalsSystem), typeof(GasFilterMaskSystem)]);
        SubscribeLocalEvent<F14DebrainedComponent, SuffocationEvent>(OnSuffocation);

        SubscribeLocalEvent<F14EyelessComponent, CanSeeAttemptEvent>(OnSeeAttempt);
    }

    private void OnOrganRemoved(Entity<OrganComponent> organ, ref OrganGotRemovedEvent args)
    {
        var category = organ.Comp.Category;
        if (category != Heart && category != Brain && category != Eyes)
            return;

        var body = args.Target;
        if (TerminatingOrDeleted(body) || !HasComp<MobStateComponent>(body))
            return;

        _changed.TryGetValue(body, out var change);
        change.HeartOut |= category == Heart;
        change.BrainOut |= category == Brain;

        if (category == Eyes)
        {
            change.EyesOut = true;
            if (TryComp<F14EyeSightComponent>(organ, out var sight))
                change.Sight = (sight.EyeDamage, sight.MinDamage);
        }

        _changed[body] = change;
    }

    private void OnOrganInserted(Entity<OrganComponent> organ, ref OrganGotInsertedEvent args)
    {
        var category = organ.Comp.Category;
        var body = args.Target;

        if (category == Eyes && TryComp<BlindableComponent>(body, out var blindable))
        {
            var sight = EnsureComp<F14EyeSightComponent>(organ);
            sight.EyeDamage = blindable.EyeDamage;
            sight.MinDamage = blindable.MinDamage;
        }

        // Spawning bodies end here: only a body already missing something has anything to give back.
        if ((category == Heart || category == Brain) && HasComp<F14DelayedDeathComponent>(body)
            || category == Eyes && HasComp<F14EyelessComponent>(body))
        {
            _changed.TryAdd(body, default);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var (body, change) in _changed)
        {
            if (TerminatingOrDeleted(body) || EntityManager.IsQueuedForDeletion(body))
                continue;

            Apply(body, change);
        }

        _changed.Clear();

        UpdateDebrained();
        UpdateDelayedDeath(frameTime);
    }

    private void Apply(EntityUid body, Change change)
    {
        var hasHeart = false;
        var hasBrain = false;
        var hasEyes = false;
        foreach (var organ in _body.EnumerateOrgans<OrganComponent>(body))
        {
            var category = organ.Comp1.Category;
            hasHeart |= category == Heart;
            hasBrain |= category == Brain;
            hasEyes |= category == Eyes;
        }

        if (change.HeartOut && !hasHeart)
            EnsureComp<F14DelayedDeathComponent>(body).HeartLost = true;

        // As live, a new heart only counts in a body that has a brain.
        if (hasHeart && hasBrain && TryComp<F14DelayedDeathComponent>(body, out var heartTimer))
            heartTimer.HeartLost = false;

        if (change.BrainOut && !hasBrain)
            Debrain(body);
        else if (hasBrain && HasComp<F14DebrainedComponent>(body))
            Rebrain(body);

        if (TryComp<F14DelayedDeathComponent>(body, out var timer) && !timer.HeartLost && !timer.BrainLost)
            RemComp<F14DelayedDeathComponent>(body);

        if (change.EyesOut && !hasEyes)
            RemoveSight(body, change.Sight);
        else if (hasEyes && RemComp<F14EyelessComponent>(body))
            _blindable.UpdateIsBlind(body);
    }

    private void Debrain(EntityUid body)
    {
        EnsureComp<F14DelayedDeathComponent>(body).BrainLost = true;

        if (HasComp<F14DebrainedComponent>(body))
            return;

        AddComp<F14DebrainedComponent>(body);
        EnsureComp<StunnedComponent>(body);
        _standing.Down(body);
    }

    private void Rebrain(EntityUid body)
    {
        RemComp<F14DebrainedComponent>(body);
        RemComp<StunnedComponent>(body);

        if (TryComp<F14DelayedDeathComponent>(body, out var timer))
            timer.BrainLost = false;

        // They stay down until they get up themselves, so the wound can still be closed. Whoever cannot crawl is stood up.
        if (_mobState.IsIncapacitated(body) || HasComp<KnockedDownComponent>(body))
            return;

        if (HasComp<CrawlerComponent>(body))
            _stun.TryCrawling(body, autoStand: false, drop: false, force: true);
        else
            _standing.Stand(body);
    }

    private void RemoveSight(EntityUid body, (int EyeDamage, int MinDamage)? sight)
    {
        if (!TryComp<BlindableComponent>(body, out var blindable))
            return;

        EnsureComp<F14EyelessComponent>(body);

        // As live, the body's eye damage goes back to what it was when these eyes went in.
        if (sight is { } stored)
        {
            _blindable.SetMinDamage((body, blindable), stored.MinDamage);
            _blindable.AdjustEyeDamage((body, blindable), stored.EyeDamage - blindable.EyeDamage);
        }

        _blindable.UpdateIsBlind((body, blindable));
    }

    private void UpdateDebrained()
    {
        var query = EntityQueryEnumerator<F14DebrainedComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            // Stun effects running out take the component with them.
            EnsureComp<StunnedComponent>(uid);
        }
    }

    private void UpdateDelayedDeath(float frameTime)
    {
        var query = EntityQueryEnumerator<F14DelayedDeathComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            comp.DeathTimer += frameTime;

            if (comp.DeathTimer < comp.DeathTime || _mobState.IsDead(uid))
                continue;

            var damage = new DamageSpecifier(ProtoMan.Index(Bloodloss), DeathDamage);
            _damageable.TryChangeDamage(uid, damage);
        }
    }

    private void OnSpeakAttempt(EntityUid uid, F14DebrainedComponent component, SpeakAttemptEvent args)
    {
        _popup.PopupEntity(Loc.GetString("speech-muted"), uid, uid);
        args.Cancel();
    }

    private void OnStandAttempt(EntityUid uid, F14DebrainedComponent component, StandAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnStandUpAttempt(Entity<F14DebrainedComponent> ent, ref StandUpAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnInhale(Entity<F14DebrainedComponent> ent, ref InhaleLocationEvent args)
    {
        // Internals already drew a breath from the tank: give it back.
        if (args.Gas is { } drawn
            && TryComp<InternalsComponent>(ent, out var internals)
            && _internals.AreInternalsWorking(internals)
            && TryComp<GasTankComponent>(internals.GasTankEntity, out var tank))
        {
            _atmosphere.Merge(tank.Air, drawn);
        }

        args.Gas = new GasMixture(Atmospherics.CellVolume);
    }

    private void OnSuffocation(Entity<F14DebrainedComponent> ent, ref SuffocationEvent args)
    {
        if (TryComp<RespiratorComponent>(ent, out var respirator))
        {
            _damageable.ChangeDamage(ent.Owner,
                respirator.Damage * ExtraSuffocation,
                interruptsDoAfters: false,
                ignoreResistances: true);
        }
    }

    private void OnSeeAttempt(EntityUid uid, F14EyelessComponent component, CanSeeAttemptEvent args)
    {
        args.Cancel();
    }

    private struct Change
    {
        public bool HeartOut;
        public bool BrainOut;
        public bool EyesOut;
        public (int EyeDamage, int MinDamage)? Sight;
    }
}
