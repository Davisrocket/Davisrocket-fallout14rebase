using System.Collections.Generic;
using Content.Server.Atmos.Components; // #Cythisiax Added
using Content.Server.Atmos.EntitySystems;
using Content.Server.Destructible; // #Cythisiax Added
using Content.Shared.Destructible.Thresholds.Triggers; // #Cythisiax Edited - trigger types live in this namespace on Wizden
using Content.Shared.Shuttles.Components; // #Cythisiax Added - ShuttleComponent is Shared on Wizden
using Content.Server.Shuttles.Components; // #Cythisiax Added
using Content.Shared.FixedPoint; // #Cythisiax Added
using Content.Shared._ft14.TribalHunt;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player; // #Cythisiax Added
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ft14.TribalHunt;

// #Cythisiax Added - what a spawned hunt hands back
public readonly record struct HuntSpawnResult(List<EntityUid> Targets, HuntPoolPrototype Pool, LocId PreyName);

/// <summary>
/// Handles spawning, tracking, and loot drops for tribal hunt targets.
/// Hunt pools decide the prey, a legendary pool gives one scaled creature and the others give a nearby pack.
/// </summary>
public sealed partial class LegendaryCreatureSpawnerSystem : EntitySystem
{
    private const int SpawnAttempts = 30;
    private const float MinSpawnDistance = 100f;
    private const float MaxSpawnDistance = 500f;
    private const float MinorPackDistanceMin = 35f;
    private const float MinorPackDistanceMax = 120f;
    // #Cythisiax Changed - pack members stay close to the centre and each gets only a few tries
    private const float MinorPackMemberDistanceMin = 1f;
    private const float MinorPackMemberDistanceMax = 8f;
    private const int MemberAttempts = 8;
    private const float MemberSpacing = 1f;

    // #Cythisiax Added - keep prey off walls and doors (so it doesn't land in a base) and away from people
    private const float WallClearance = 3f;
    private const float PlayerClearance = 15f;

    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!; // #Cythisiax Fixed - was declared twice
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private EntityLookupSystem _lookup = default!; // #Cythisiax Added
    [Dependency] private SharedTransformSystem _transformSystem = default!;

    // #Cythisiax Added - pools sorted by weight, rebuilt only when prototypes reload
    private List<HuntPoolPrototype>? _pools;
    private readonly HashSet<string> _reportedMissing = new();

    public override void Initialize()
    {
        base.Initialize();
        // Subscribe to MobStateChanged instead of DestructionEventArgs so the entity
        // still has a valid TransformComponent when we spawn loot and raise events.
        // #Cythisiax Changed - listens on HuntPreyComponent now so every prey is covered
        SubscribeLocalEvent<HuntPreyComponent, MobStateChangedEvent>(OnPreyMobStateChanged);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        _pools = null;
        _reportedMissing.Clear();
    }

    private List<HuntPoolPrototype> GetPools()
    {
        if (_pools != null)
            return _pools;

        var pools = new List<HuntPoolPrototype>();
        foreach (var pool in _prototypeManager.EnumeratePrototypes<HuntPoolPrototype>())
        {
            foreach (var member in pool.Members)
            {
                if (!_prototypeManager.HasIndex<EntityPrototype>(member.Entity)
                    && _reportedMissing.Add(member.Entity))
                {
                    Log.Error($"Hunt pool {pool.ID} lists entity {member.Entity} which does not exist.");
                }
            }

            pools.Add(pool);
        }

        pools.Sort((a, b) => a.MinHunterWeight.CompareTo(b.MinHunterWeight));
        _pools = pools;
        return pools;
    }

    private bool HasUsableMember(HuntPoolPrototype pool)
    {
        foreach (var member in pool.Members)
        {
            if (_prototypeManager.HasIndex<EntityPrototype>(member.Entity))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The pool a war party of this weight would get, or null if no pool is usable.
    /// </summary>
    public HuntPoolPrototype? GetPoolFor(int hunterWeight)
    {
        HuntPoolPrototype? best = null;
        foreach (var pool in GetPools())
        {
            if (pool.MinHunterWeight > hunterWeight)
                break;

            if (HasUsableMember(pool))
                best = pool;
        }

        return best;
    }

    /// <summary>
    /// Lowest MinHunterWeight among legendary pools, int.MaxValue if there are none.
    /// </summary>
    public int LegendaryWeight
    {
        get
        {
            var weight = int.MaxValue;
            foreach (var pool in GetPools())
            {
                if (pool.Legendary && pool.MinHunterWeight < weight)
                    weight = pool.MinHunterWeight;
            }

            return weight;
        }
    }

    /// <summary>
    /// Spawns the prey for a war party of this weight around the origin.
    /// </summary>
    public bool TrySpawnHunt(MapCoordinates origin, int hunterWeight, out HuntSpawnResult result)
    {
        result = default;

        var pool = GetPoolFor(hunterWeight);
        if (pool == null)
            return false;

        var usable = new List<HuntPoolEntry>();
        foreach (var member in pool.Members)
        {
            if (_prototypeManager.HasIndex<EntityPrototype>(member.Entity))
                usable.Add(member);
        }

        var entry = usable[_random.Next(usable.Count)];
        var desiredCount = Math.Max(1, _random.Next(entry.MinCount, Math.Max(entry.MinCount, entry.MaxCount) + 1));

        var minDistance = pool.Legendary ? MinSpawnDistance : MinorPackDistanceMin;
        var maxDistance = pool.Legendary ? MaxSpawnDistance : MinorPackDistanceMax;

        EntityCoordinates centerCoords = default;
        MapCoordinates centerMap = default;
        EntityUid centerGrid = default;
        var centerFound = false;

        for (var i = 0; i < SpawnAttempts; i++)
        {
            var offset = _random.NextVector2(minDistance, maxDistance);
            var candidate = new MapCoordinates(origin.Position + offset, origin.MapId);

            if (!TryGetValidSpawnCoordinates(candidate, out centerCoords, out centerGrid))
                continue;

            centerMap = candidate;
            centerFound = true;
            break;
        }

        if (!centerFound)
            return false;

        var targets = new List<EntityUid>(desiredCount);
        var usedSpots = new List<MapCoordinates>();

        for (var i = 0; i < desiredCount; i++)
        {
            var spawnCoords = centerCoords;
            var found = false;

            if (i == 0)
            {
                // the first one takes the centre itself
                found = true;
                usedSpots.Add(centerMap);
            }
            else
            {
                for (var attempt = 0; attempt < MemberAttempts; attempt++)
                {
                    var offset = _random.NextVector2(MinorPackMemberDistanceMin, MinorPackMemberDistanceMax);
                    var candidate = new MapCoordinates(centerMap.Position + offset, centerMap.MapId);

                    if (!TryGetValidSpawnCoordinates(candidate, out spawnCoords, out var grid) || grid != centerGrid)
                        continue;

                    var crowded = false;
                    foreach (var spot in usedSpots)
                    {
                        if ((spot.Position - candidate.Position).Length() < MemberSpacing)
                        {
                            crowded = true;
                            break;
                        }
                    }

                    if (crowded)
                        continue;

                    usedSpots.Add(candidate);
                    found = true;
                    break;
                }
            }

            if (!found)
                continue;

            targets.Add(CreatePrey(pool, entry, spawnCoords));
        }

        if (targets.Count < Math.Min(entry.MinCount, desiredCount) || targets.Count == 0)
        {
            foreach (var creature in targets)
            {
                if (Exists(creature))
                    QueueDel(creature);
            }

            return false;
        }

        result = new HuntSpawnResult(targets, pool, entry.Name);
        return true;
    }

    private EntityUid CreatePrey(HuntPoolPrototype pool, HuntPoolEntry entry, EntityCoordinates coords)
    {
        var creature = Spawn(entry.Entity, coords);
        var name = Loc.GetString(entry.Name);

        if (Math.Abs(entry.HealthMultiplier - 1f) > 0.001f)
            ApplyHealthMultiplier(creature, entry.HealthMultiplier);

        var prey = EnsureComp<HuntPreyComponent>(creature);
        prey.Trophy = entry.Trophy;
        prey.TrophyCount = entry.TrophyCount;
        prey.Legendary = pool.Legendary;

        if (pool.Legendary)
        {
            var legComp = EnsureComp<LegendaryCreatureComponent>(creature);
            legComp.CreatureName = name;
            legComp.LeatherDropCount = 3;
            legComp.RevealLocation = true;
        }
        else
        {
            var minorComp = EnsureComp<MinorHuntCreatureComponent>(creature);
            minorComp.CreatureName = name;
            minorComp.RevealLocation = true;
        }

        return creature;
    }

    private void ApplyHealthMultiplier(EntityUid creature, float multiplier)
    {
        if (!TryComp(creature, out MobThresholdsComponent? thresholds))
            return;

        ScaleThreshold(creature, MobState.Critical, thresholds, multiplier);
        ScaleThreshold(creature, MobState.Dead, thresholds, multiplier);
        ScaleDestructible(creature, multiplier); // #Cythisiax Added
    }

    // #Cythisiax Added - every mob blows apart after 1000 blunt (and burns to ash after 1500 heat). A legendary
    // deathclaw has 3 times the health so it only dies at 1500, which meant clubs and fists blew it up before it
    // died. No body, no leather and the hunt failed. Raise those limits by the same amount as the health
    private void ScaleDestructible(EntityUid creature, float multiplier)
    {
        if (!TryComp<DestructibleComponent>(creature, out var destructible))
            return;

        foreach (var threshold in destructible.Thresholds)
        {
            threshold.Trigger = threshold.Trigger switch
            {
                // #Cythisiax Fixed - these break points are whole numbers, so round the scaled value instead of treating it as a fraction
                DamageTypeTrigger type => new DamageTypeTrigger
                    { DamageType = type.DamageType, Damage = (int) MathF.Round((float) type.Damage * multiplier) },
                DamageGroupTrigger group => new DamageGroupTrigger
                    { DamageGroup = group.DamageGroup, Damage = (int) MathF.Round((float) group.Damage * multiplier) },
                DamageTrigger total => new DamageTrigger { Damage = (int) MathF.Round((float) total.Damage * multiplier) },
                var other => other,
            };
        }
    }

    private void ScaleThreshold(EntityUid creature, MobState state, MobThresholdsComponent thresholds, float multiplier)
    {
        var threshold = _mobThreshold.GetThresholdForState(creature, state, thresholds);
        if (threshold <= 0)
            return;

        _mobThreshold.SetMobStateThreshold(creature, FixedPoint2.New(threshold.Float() * multiplier), state, thresholds);
    }

    private bool TryGetValidSpawnCoordinates(MapCoordinates mapCoords, out EntityCoordinates spawnCoords, out EntityUid grid)
    {
        spawnCoords = default;
        grid = default;

        if (!_mapSystem.TryFindGridAt(mapCoords, out var gridUid, out var gridComp))
            return false;

        // #Cythisiax Added - never put prey on a ship
        if (HasComp<ShuttleComponent>(gridUid))
            return false;

        var tileIndices = _mapSystem.CoordinatesToTile(gridUid, gridComp, mapCoords);
        var gridCoords = _mapSystem.GridTileToLocal(gridUid, gridComp, tileIndices);
        var tileRef = _mapSystem.GetTileRef(gridUid, gridComp, gridCoords);

        // #Misfits Fix - Also reject air-blocked tiles (inside walls, sealed rooms) and
        // space tiles. Using only IsTileBlocked with MobMask missed fully enclosed areas
        // where no mob-collidable fixture overlaps the exact tile center.
        if (_turf.IsSpace(tileRef) // #Cythisiax Edited - Wizden TurfSystem.IsSpace replaces Tile.IsSpace()
            || _turf.IsTileBlocked(tileRef, CollisionGroup.MobMask)
            || _atmosphere.IsTileAirBlocked(gridUid, tileIndices, mapGridComp: gridComp))
            return false;

        // #Cythisiax Added - Tribal Council ask, great hunt deathclaws kept landing in walls and faction bases.
        // Nothing next to a wall or door, and nobody standing close by
        var mapPos = _transformSystem.ToMapCoordinates(gridCoords);
        if (_lookup.GetEntitiesInRange<AirtightComponent>(mapPos, WallClearance).Count > 0
            || _lookup.GetEntitiesInRange<ActorComponent>(mapPos, PlayerClearance).Count > 0)
            return false;

        spawnCoords = gridCoords;
        grid = gridUid;
        return true;
    }

    /// <summary>
    /// Fires when a hunt prey transitions to Dead. The entity still has a valid
    /// TransformComponent here, so physics queries and loot spawns are safe.
    /// </summary>
    private void OnPreyMobStateChanged(EntityUid uid, HuntPreyComponent prey, MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        // Cache coordinates while the entity is still fully intact.
        var coords = _transformSystem.GetMoverCoordinates(uid);

        if (prey.Legendary)
        {
            var count = TryComp<LegendaryCreatureComponent>(uid, out var legendary) ? legendary.LeatherDropCount : 3;
            for (var i = 0; i < count; i++)
            {
                Spawn("TribalLegendaryLeather", coords);
            }
        }

        // #Cythisiax Changed - one broadcast event for every prey, the old legendary only event is gone
        RaiseLocalEvent(new HuntPreyKilledEvent(uid));

        // the body leaves the tribal map once it is dead
        RemComp<LegendaryCreatureComponent>(uid);
        RemComp<MinorHuntCreatureComponent>(uid);
    }
}
