// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared._ft14.Medical.Targeting;
using Content.Shared.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Explosion;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Throwing;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ft14.Medical.Targeting;

/// <summary>
/// Keeps a damage tally for each limb next to the body's own damage, stops and severs limbs that take too much.
/// </summary>
/// <remarks>
/// Only reads what the body took, so total damage, resistances and time to kill are Wizden's. Hand removal, severing and
/// the status shown to players are done on the next update, never inside the damage event.
/// </remarks>
public sealed partial class F14LimbDamageSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DetachableOrganSystem _detach = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    [Dependency] private EntityQuery<BodyComponent> _bodyQuery = default!;
    [Dependency] private EntityQuery<OrganComponent> _organQuery = default!;
    [Dependency] private EntityQuery<HandOrganComponent> _handQuery = default!;
    [Dependency] private EntityQuery<F14LimbDamageComponent> _limbQuery = default!;
    [Dependency] private EntityQuery<F14LimbDisabledComponent> _disabledQuery = default!;
    [Dependency] private EntityQuery<F14TargetingComponent> _targetingQuery = default!;

    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";
    private static readonly ProtoId<DamageTypePrototype> Slash = "Slash";
    private static readonly ProtoId<DamageTypePrototype> Piercing = "Piercing";
    private static readonly ProtoId<DamageTypePrototype> Heat = "Heat";
    private static readonly ProtoId<DamageTypePrototype> Shock = "Shock";
    private static readonly ProtoId<DamageTypePrototype> Cold = "Cold";
    private static readonly ProtoId<DamageTypePrototype> Caustic = "Caustic";

    /// <summary>The only damage limbs take: the brute and burn groups.</summary>
    private static readonly ProtoId<DamageTypePrototype>[] LimbTypes =
        [Blunt, Slash, Piercing, Heat, Shock, Cold, Caustic];

    // Indexed by zone, Groin has no organ of its own.
    private static readonly ProtoId<OrganCategoryPrototype>[] Categories =
    [
        "Head", "Torso", "Torso", "ArmLeft", "HandLeft", "ArmRight", "HandRight", "LegLeft", "FootLeft", "LegRight",
        "FootRight",
    ];

    // The odds for attackers that cannot aim. The groin's share goes to the torso.
    private static readonly (F14TargetZone Zone, float Weight)[] RandomOdds =
    [
        (F14TargetZone.Head, 0.1f),
        (F14TargetZone.Torso, 0.4f),
        (F14TargetZone.ArmLeft, 0.1f),
        (F14TargetZone.HandLeft, 0.05f),
        (F14TargetZone.ArmRight, 0.1f),
        (F14TargetZone.HandRight, 0.05f),
        (F14TargetZone.LegLeft, 0.1f),
        (F14TargetZone.FootLeft, 0.05f),
        (F14TargetZone.LegRight, 0.1f),
        (F14TargetZone.FootRight, 0.05f),
    ];

    // An attack aimed at the torso also hits one of these, half of the time.
    private static readonly F14TargetZone[] SpreadZones =
    [
        F14TargetZone.Head, F14TargetZone.ArmRight, F14TargetZone.HandRight, F14TargetZone.ArmLeft,
        F14TargetZone.HandLeft, F14TargetZone.LegRight, F14TargetZone.FootRight, F14TargetZone.LegLeft,
        F14TargetZone.FootLeft,
    ];

    private static readonly Dictionary<F14LimbIntegrity, float> DefaultThresholds = new()
    {
        { F14LimbIntegrity.Healthy, 10f },
        { F14LimbIntegrity.LightlyWounded, 20f },
        { F14LimbIntegrity.SomewhatWounded, 40f },
        { F14LimbIntegrity.ModeratelyWounded, 60f },
        { F14LimbIntegrity.HeavilyWounded, 75f },
        { F14LimbIntegrity.CriticallyWounded, 90f },
    };

    private const float ExplosionMultiplier = 0.25f;
    private const float SelfHealInterval = 30f;
    private const float SelfHealAmount = 5f;
    private const float SelfHealCaustic = 0.5f;

    private bool _enabled = true;
    private float _selfHealTimer;

    private HashSet<EntityUid> _dirty = new();
    private HashSet<EntityUid> _refreshing = new();
    private readonly List<(EntityUid Body, EntityUid Organ)> _severing = new();

    // Set just before the damage they describe, dropped on the next update.
    private readonly HashSet<EntityUid> _blasted = new();
    private readonly HashSet<EntityUid> _thrownAt = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, MapInitEvent>(OnBodyMapInit);

        SubscribeLocalEvent<F14TargetingComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<F14TargetingComponent, GetExplosionResistanceEvent>(OnExplosion);
        SubscribeLocalEvent<F14TargetingComponent, ThrowHitByEvent>(OnThrowHit);
        SubscribeLocalEvent<F14TargetingComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<F14TargetingComponent, OrganInsertedIntoEvent>(OnOrganInserted);
        SubscribeLocalEvent<F14TargetingComponent, OrganRemovedFromEvent>(OnOrganRemoved);

        Subs.CVar(_config, F14TargetingCVars.LimbDamageEnabled, OnToggled, true);
    }

    /// <summary>Damage this limb has taken.</summary>
    public FixedPoint2 GetLimbDamage(EntityUid organ)
    {
        return _limbQuery.TryComp(organ, out var limb) ? Total(limb) : FixedPoint2.Zero;
    }

    /// <summary>A copy of the damage on each hurt limb, null for a body without limb damage.</summary>
    public Dictionary<F14TargetZone, Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>>? GetZoneDamage(EntityUid body)
    {
        if (!_enabled || !_targetingQuery.HasComp(body))
            return null;

        var result = new Dictionary<F14TargetZone, Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>>();
        for (var zone = F14TargetZone.Head; zone <= F14TargetZone.FootRight; zone++)
        {
            // The groin is the torso.
            if (zone == F14TargetZone.Groin
                || !TryGetOrgan(body, zone, out var organ, out _)
                || !_limbQuery.TryComp(organ, out var limb))
            {
                continue;
            }

            var damage = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>();
            foreach (var (type, value) in limb.Damage)
            {
                if (value > FixedPoint2.Zero)
                    damage.Add(type, value);
            }

            if (damage.Count > 0)
                result.Add(zone, damage);
        }

        return result;
    }

    private void OnBodyMapInit(Entity<BodyComponent> ent, ref MapInitEvent args)
    {
        // Every species that can be operated on has limbs worth aiming at.
        if (HasComp<F14SurgeryTargetComponent>(ent))
            EnsureComp<F14TargetingComponent>(ent);
    }

#pragma warning disable CS0618 // The only event that carries both what the body really took and who did it.
    private void OnDamageChanged(Entity<F14TargetingComponent> ent, ref DamageChangedEvent args)
#pragma warning restore CS0618
    {
        if (!_enabled)
            return;

        // Damage set outright (rejuvenate, admin): only a type the body no longer has at all is cleared from the limbs.
        if (args.DamageDelta is not { Empty: false } delta)
        {
            if (AnyLimbDamaged(ent))
                Reconcile(ent, args.Damageable);

            return;
        }

        var hurt = false;
        var healed = false;
        foreach (var (type, value) in delta.DamageDict)
        {
            if (!IsLimbType(type))
                continue;

            hurt |= value > FixedPoint2.Zero;
            healed |= value < FixedPoint2.Zero;
        }

        if (healed && AnyLimbDamaged(ent))
            Heal(ent, args.Damageable, delta.DamageDict, args.Origin);

        if (hurt)
            Hurt(ent, delta.DamageDict, args.Origin);
    }

    private void Hurt(EntityUid body, Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2> delta, EntityUid? origin)
    {
        if (!_bodyQuery.TryComp(body, out var comp) || comp.Organs is not { } organs)
            return;

        var blasted = _blasted.Remove(body);
        var thrown = _thrownAt.Remove(body);

        // Nobody did this (fire, explosion, pressure): every limb takes it.
        if (origin == null)
        {
            var multiplier = blasted ? ExplosionMultiplier : 1f;
            var contained = organs.ContainedEntities;
            for (var i = 0; i < contained.Count; i++)
            {
                if (_organQuery.TryComp(contained[i], out var organ) && IsZoneCategory(organ.Category))
                    HurtLimb(body, contained[i], organ, delta, multiplier);
            }

            return;
        }

        if (thrown || !TryGetAimer(origin.Value, out var aimer))
        {
            HurtZone(body, RandomZone(), delta);
            return;
        }

        var zone = aimer.Zone == F14TargetZone.Groin ? F14TargetZone.Torso : aimer.Zone;
        HurtZone(body, zone, delta);

        if (zone == F14TargetZone.Torso && _random.Next(18) < SpreadZones.Length)
            HurtZone(body, _random.Pick(SpreadZones), delta);
    }

    private void HurtZone(
        EntityUid body,
        F14TargetZone zone,
        Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2> delta)
    {
        // Aiming at a limb that is already gone hits no limb.
        if (TryGetOrgan(body, zone, out var organ, out var comp))
            HurtLimb(body, organ, comp, delta, 1f);
    }

    private void HurtLimb(
        EntityUid body,
        EntityUid uid,
        OrganComponent organ,
        Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2> delta,
        float multiplier)
    {
        var limb = EnsureComp<F14LimbDamageComponent>(uid);
        var scale = PartMultiplier(organ.Category) * multiplier;
        var severing = false;

        foreach (var (type, value) in delta)
        {
            if (value <= FixedPoint2.Zero || !IsLimbType(type))
                continue;

            var added = FixedPoint2.New(value.Float() * TypeMultiplier(type) * scale);
            if (added <= FixedPoint2.Zero)
                continue;

            limb.Damage[type] = limb.Damage.GetValueOrDefault(type) + added;
            severing |= type != Shock;
        }

        UpdateDisabled(body, uid, limb);
        _dirty.Add(body);

        if (severing && CanSever(organ.Category, limb) && Total(limb) >= limb.SeverThreshold)
            _severing.Add((body, uid));
    }

    /// <summary>
    /// The limb the healer aims at is treated first, the rest of the healing is shared out in proportion.
    /// </summary>
    private void Heal(
        EntityUid body,
        DamageableComponent damageable,
        Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2> delta,
        EntityUid? origin)
    {
        if (!_bodyQuery.TryComp(body, out var comp) || comp.Organs is not { } organs)
            return;

        var left = _damageable.GetPositiveDamage((body, damageable));

        EntityUid aimed = default;
        OrganComponent? aimedOrgan = null;
        F14LimbDamageComponent? aimedLimb = null;
        if (origin is { } healer
            && TryGetAimer(healer, out var aimer)
            && TryGetOrgan(body, aimer.Zone, out aimed, out aimedOrgan))
        {
            _limbQuery.TryComp(aimed, out aimedLimb);
        }

        var contained = organs.ContainedEntities;
        foreach (var (type, value) in delta)
        {
            if (value >= FixedPoint2.Zero || !IsLimbType(type))
                continue;

            var healing = -value.Float();
            var after = left.DamageDict.GetValueOrDefault(type).Float();
            var before = after + healing;

            if (aimedLimb != null && aimedOrgan != null && aimedLimb.Damage.TryGetValue(type, out var current))
            {
                var scale = PartMultiplier(aimedOrgan.Category);
                var taken = MathF.Min(current.Float(), healing * scale);
                aimedLimb.Damage[type] = current - FixedPoint2.New(taken);
                healing -= taken / scale;
            }

            var keep = after <= 0f ? 0f : MathF.Max(0f, 1f - healing / before);
            if (keep >= 1f)
                continue;

            for (var i = 0; i < contained.Count; i++)
            {
                if (_limbQuery.TryComp(contained[i], out var limb) && limb.Damage.TryGetValue(type, out var damage))
                    limb.Damage[type] = FixedPoint2.New(damage.Float() * keep);
            }
        }

        UpdateAllDisabled(body);
    }

    private void Reconcile(EntityUid body, DamageableComponent damageable)
    {
        if (!_bodyQuery.TryComp(body, out var comp) || comp.Organs is not { } organs)
            return;

        var left = _damageable.GetPositiveDamage((body, damageable));
        var contained = organs.ContainedEntities;
        for (var i = 0; i < contained.Count; i++)
        {
            if (!_limbQuery.TryComp(contained[i], out var limb))
                continue;

            foreach (var type in LimbTypes)
            {
                if (!left.DamageDict.ContainsKey(type))
                    limb.Damage.Remove(type);
            }
        }

        UpdateAllDisabled(body);
    }

    private bool AnyLimbDamaged(EntityUid body)
    {
        if (!_bodyQuery.TryComp(body, out var comp) || comp.Organs is not { } organs)
            return false;

        var contained = organs.ContainedEntities;
        for (var i = 0; i < contained.Count; i++)
        {
            if (_limbQuery.TryComp(contained[i], out var limb) && Total(limb) > FixedPoint2.Zero)
                return true;
        }

        return false;
    }

    private void UpdateAllDisabled(EntityUid body)
    {
        if (!_bodyQuery.TryComp(body, out var comp) || comp.Organs is not { } organs)
            return;

        var contained = organs.ContainedEntities;
        for (var i = 0; i < contained.Count; i++)
        {
            if (_limbQuery.TryComp(contained[i], out var limb))
                UpdateDisabled(body, contained[i], limb);
        }

        _dirty.Add(body);
    }

    private void UpdateDisabled(EntityUid body, EntityUid organ, F14LimbDamageComponent limb)
    {
        var total = Total(limb);

        if (total >= Threshold(limb, F14LimbIntegrity.CriticallyWounded))
            SetDisabled(body, organ, true);
        else if (total <= Threshold(limb, F14LimbIntegrity.ModeratelyWounded))
            SetDisabled(body, organ, false);
    }

    private void SetDisabled(EntityUid body, EntityUid organ, bool disabled)
    {
        if (_disabledQuery.HasComp(organ) == disabled)
            return;

        if (disabled)
            AddComp<F14LimbDisabledComponent>(organ);
        else
            RemComp<F14LimbDisabledComponent>(organ);

        var ev = new F14LimbDisabledChangedEvent(organ, disabled);
        RaiseLocalEvent(body, ref ev);
        _dirty.Add(body);
    }

    private void OnExplosion(Entity<F14TargetingComponent> ent, ref GetExplosionResistanceEvent args)
    {
        _blasted.Add(ent);
    }

    private void OnThrowHit(Entity<F14TargetingComponent> ent, ref ThrowHitByEvent args)
    {
        // As live, a thrown thing lands on a random part whoever threw it.
        _thrownAt.Add(ent);
    }

    private void OnMobStateChanged(Entity<F14TargetingComponent> ent, ref MobStateChangedEvent args)
    {
        _dirty.Add(ent);
    }

    private void OnOrganInserted(Entity<F14TargetingComponent> ent, ref OrganInsertedIntoEvent args)
    {
        _dirty.Add(ent);

        // A limb freshly put on works: it keeps its damage, but no more than a working limb can carry.
        if (!_limbQuery.TryComp(args.Organ, out var limb))
            return;

        var total = Total(limb).Float();
        var most = Threshold(limb, F14LimbIntegrity.ModeratelyWounded);
        if (total > most)
        {
            foreach (var type in LimbTypes)
            {
                if (limb.Damage.TryGetValue(type, out var damage))
                    limb.Damage[type] = FixedPoint2.New(damage.Float() * most / total);
            }
        }

        SetDisabled(ent, args.Organ, false);
    }

    private void OnOrganRemoved(Entity<F14TargetingComponent> ent, ref OrganRemovedFromEvent args)
    {
        if (!TerminatingOrDeleted(ent))
            _dirty.Add(ent);
    }

    private void OnToggled(bool enabled)
    {
        _enabled = enabled;
        _severing.Clear();

        var query = EntityQueryEnumerator<F14TargetingComponent, DamageableComponent>();
        while (query.MoveNext(out var uid, out _, out var damageable))
        {
            _dirty.Add(uid);

            if (enabled)
            {
                // The body may have been healed meanwhile.
                Reconcile(uid, damageable);
                continue;
            }

            if (!_bodyQuery.TryComp(uid, out var body) || body.Organs is not { } organs)
                continue;

            foreach (var organ in organs.ContainedEntities)
            {
                SetDisabled(uid, organ, false);
            }
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _blasted.Clear();
        _thrownAt.Clear();

        if (_enabled)
            UpdateSelfHeal(frameTime);

        // By index: losing a limb can hurt the body and add to the list.
        for (var i = 0; i < _severing.Count; i++)
        {
            var (body, organ) = _severing[i];

            // Listed twice or gone already: the organ is no longer in this body.
            if (!TerminatingOrDeleted(body)
                && !TerminatingOrDeleted(organ)
                && _organQuery.TryComp(organ, out var comp)
                && comp.Body == body
                && HasComp<DetachableOrganComponent>(organ))
            {
                _detach.Detach(organ);
            }
        }

        _severing.Clear();

        if (_dirty.Count == 0)
            return;

        // Taking hands away raises events that may mark bodies again.
        (_dirty, _refreshing) = (_refreshing, _dirty);

        foreach (var body in _refreshing)
        {
            if (TerminatingOrDeleted(body) || !_targetingQuery.TryComp(body, out var targeting))
                continue;

            UpdateHands(body, targeting);
            UpdateStatus(body, targeting);
        }

        _refreshing.Clear();
    }

    /// <summary>As live, a limb that is not too badly hurt slowly mends on its own while its owner lives.</summary>
    private void UpdateSelfHeal(float frameTime)
    {
        _selfHealTimer += frameTime;
        if (_selfHealTimer < SelfHealInterval)
            return;

        _selfHealTimer = 0f;

        var query = EntityQueryEnumerator<F14LimbDamageComponent, OrganComponent>();
        while (query.MoveNext(out var uid, out var limb, out var organ))
        {
            if (organ.Body is not { } body || !_targetingQuery.HasComp(body) || _mobState.IsDead(body))
                continue;

            var total = Total(limb);
            if (total <= FixedPoint2.Zero || total > Threshold(limb, F14LimbIntegrity.HeavilyWounded))
                continue;

            var scale = PartMultiplier(organ.Category);
            foreach (var type in LimbTypes)
            {
                if (!limb.Damage.TryGetValue(type, out var damage))
                    continue;

                var amount = FixedPoint2.New((type == Caustic ? SelfHealCaustic : SelfHealAmount) * scale);
                limb.Damage[type] = FixedPoint2.Max(FixedPoint2.Zero, damage - amount);
            }

            UpdateDisabled(body, uid, limb);
            _dirty.Add(body);
        }
    }

    private void UpdateHands(EntityUid body, F14TargetingComponent targeting)
    {
        if (!_bodyQuery.TryComp(body, out var comp) || comp.Organs is not { } organs)
            return;

        var leftArmOut = TryGetOrgan(body, F14TargetZone.ArmLeft, out var arm, out _) && _disabledQuery.HasComp(arm);
        var rightArmOut = TryGetOrgan(body, F14TargetZone.ArmRight, out arm, out _) && _disabledQuery.HasComp(arm);

        var contained = organs.ContainedEntities;
        for (var i = 0; i < contained.Count; i++)
        {
            var uid = contained[i];
            if (!_handQuery.TryComp(uid, out var hand) || !_organQuery.TryComp(uid, out var organ))
                continue;

            var id = hand.HandID;
            var data = hand.Data;
            var armOut = organ.Category == Categories[(int) F14TargetZone.HandLeft] && leftArmOut
                || organ.Category == Categories[(int) F14TargetZone.HandRight] && rightArmOut;

            if (armOut || _disabledQuery.HasComp(uid))
            {
                if (!_hands.TryGetHand((body, null), id, out _))
                    continue;

                targeting.RemovedHands.Add(id);
                _hands.RemoveHand((body, null), id);
            }
            else if (targeting.RemovedHands.Remove(id))
            {
                _hands.AddHand((body, null), id, data);
            }
        }
    }

    private void UpdateStatus(EntityUid body, F14TargetingComponent targeting)
    {
        var dead = _mobState.IsDead(body);
        var changed = false;

        for (var zone = F14TargetZone.Head; zone <= F14TargetZone.FootRight; zone++)
        {
            F14LimbIntegrity level;
            if (dead)
                level = F14LimbIntegrity.Dead;
            else if (!_enabled)
                level = F14LimbIntegrity.Healthy;
            else if (!TryGetOrgan(body, zone, out var organ, out _))
                level = F14LimbIntegrity.Severed;
            else
                level = Level(organ);

            if (targeting.Status.TryGetValue(zone, out var old) && old == level)
                continue;

            targeting.Status[zone] = level;
            changed = true;
        }

        if (changed)
            Dirty(body, targeting);
    }

    private F14LimbIntegrity Level(EntityUid organ)
    {
        if (_disabledQuery.HasComp(organ))
            return F14LimbIntegrity.Disabled;

        if (!_limbQuery.TryComp(organ, out var limb))
            return F14LimbIntegrity.Healthy;

        var total = Total(limb);
        for (var level = F14LimbIntegrity.Healthy; level < F14LimbIntegrity.CriticallyWounded; level++)
        {
            if (total <= Threshold(limb, level))
                return level;
        }

        return F14LimbIntegrity.CriticallyWounded;
    }

    /// <summary>The entity itself, or whoever holds the gun or tool it used.</summary>
    private bool TryGetAimer(EntityUid origin, out F14TargetingComponent aimer)
    {
        if (_targetingQuery.TryComp(origin, out var own))
        {
            aimer = own;
            return true;
        }

        if (TryComp(origin, out TransformComponent? xform) && _targetingQuery.TryComp(xform.ParentUid, out var holder))
        {
            aimer = holder;
            return true;
        }

        aimer = default!;
        return false;
    }

    private bool TryGetOrgan(EntityUid body, F14TargetZone zone, out EntityUid organ, out OrganComponent component)
    {
        if (_bodyQuery.TryComp(body, out var comp) && comp.Organs is { } organs)
        {
            var category = Categories[(int) zone];
            var contained = organs.ContainedEntities;
            for (var i = 0; i < contained.Count; i++)
            {
                if (_organQuery.TryComp(contained[i], out var found) && found.Category == category)
                {
                    organ = contained[i];
                    component = found;
                    return true;
                }
            }
        }

        organ = default;
        component = default!;
        return false;
    }

    private F14TargetZone RandomZone()
    {
        var total = 0f;
        foreach (var (_, weight) in RandomOdds)
        {
            total += weight;
        }

        var roll = _random.NextFloat() * total;
        foreach (var (zone, weight) in RandomOdds)
        {
            if (roll <= weight)
                return zone;

            roll -= weight;
        }

        return F14TargetZone.Torso;
    }

    private static bool IsLimbType(ProtoId<DamageTypePrototype> type)
    {
        return Array.IndexOf(LimbTypes, type) >= 0;
    }

    private static bool IsZoneCategory(ProtoId<OrganCategoryPrototype>? category)
    {
        return category is { } id && Array.IndexOf(Categories, id) >= 0;
    }

    private static FixedPoint2 Total(F14LimbDamageComponent limb)
    {
        var total = FixedPoint2.Zero;
        foreach (var value in limb.Damage.Values)
        {
            total += value;
        }

        return total;
    }

    private static float Threshold(F14LimbDamageComponent limb, F14LimbIntegrity level)
    {
        return limb.Thresholds != null && limb.Thresholds.TryGetValue(level, out var value)
            ? value
            : DefaultThresholds[level];
    }

    private static bool CanSever(ProtoId<OrganCategoryPrototype>? category, F14LimbDamageComponent limb)
    {
        if (category == Categories[(int) F14TargetZone.Torso])
            return false;

        return limb.CanSever ?? category != Categories[(int) F14TargetZone.Head];
    }

    /// <summary>How much of the body's damage a limb of this kind counts.</summary>
    private static float PartMultiplier(ProtoId<OrganCategoryPrototype>? category)
    {
        if (category == Categories[(int) F14TargetZone.Head])
            return 0.5f;

        return category == Categories[(int) F14TargetZone.Torso] ? 1f : 0.7f;
    }

    /// <summary>Live's PartDamage modifier set.</summary>
    private static float TypeMultiplier(ProtoId<DamageTypePrototype> type)
    {
        if (type == Slash)
            return 1.2f;

        if (type == Blunt || type == Heat)
            return 0.8f;

        return type == Caustic ? 1f : 0.5f;
    }
}
