// #Cythisiax Added - ported from fork Content.Server/Spawners/EntitySystems/SpawnerSystem.cs (IsPlayerNearby, ShouldBlockSpawn, IsPrototypePopulationCapped)
using Content.Server.Spawners.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.SSDIndicator;
using Robust.Shared.Player;

namespace Content.Server.Spawners.EntitySystems;

// Gate checks for TimedSpawnerComponent, run before the Wizden spawn roll in OnTimerFired.
public sealed partial class SpawnerSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityQuery<TransformComponent> _xformQuery = default!;

    private const float SpawnBlockRange = 15f;

    /// <summary>
    /// Returns false when this timed spawner must not fire this tick (proximity, spawn-block or population cap).
    /// </summary>
    private bool PassesSpawnGates(EntityUid uid, TimedSpawnerComponent component)
    {
        // Checked first because it's the cheapest early-out for the majority of dormant spawners.
        if (!IsPlayerNearby(uid, component))
            return false;

        if (ShouldBlockSpawn(uid, component))
            return false;

        if (IsPrototypePopulationCapped(uid, component))
            return false;

        return true;
    }

    // Proximity activation: only fire if a living, non-SSD, connected humanoid player is within ActivationRange.
    private bool IsPlayerNearby(EntityUid uid, TimedSpawnerComponent component)
    {
        // 0 or negative = feature disabled, spawner always active.
        if (component.ActivationRange <= 0f)
            return true;

        if (!_xformQuery.TryGetComponent(uid, out var xform) || xform.MapUid == null)
            return false;

        var mapPos = _transform.GetMapCoordinates(uid, xform: xform);

        foreach (var entity in _lookup.GetEntitiesInRange(mapPos, component.ActivationRange))
        {
            if (!Exists(entity) || entity == uid)
                continue;

            if (TryComp(entity, out MobStateComponent? mob) &&
                (mob.CurrentState == MobState.Alive || mob.CurrentState == MobState.Critical) &&
                HasComp<HumanoidProfileComponent>(entity) &&
                HasComp<ActorComponent>(entity))
            {
                if (!TryComp<SSDIndicatorComponent>(entity, out var ssd) || !ssd.IsSSD)
                    return true;
            }
        }

        return false;
    }

    // Map-wide alive population cap: counts alive mobs on the same map whose prototype matches this spawner's list.
    private bool IsPrototypePopulationCapped(EntityUid uid, TimedSpawnerComponent component)
    {
        if (component.MaxAlivePerPrototype <= 0)
            return false;

        if (!_xformQuery.TryGetComponent(uid, out var xform) || xform.MapUid == null)
            return true;

        var spawnerMapUid = xform.MapUid.Value;
        var count = 0;

        var mobQuery = EntityQueryEnumerator<MobStateComponent, MetaDataComponent, TransformComponent>();
        while (mobQuery.MoveNext(out _, out var mob, out var meta, out var mobXform))
        {
            if (mob.CurrentState != MobState.Alive && mob.CurrentState != MobState.Critical)
                continue;

            if (mobXform.MapUid != spawnerMapUid)
                continue;

            if (meta.EntityPrototype?.ID is not { } protoId)
                continue;

            if (!component.Prototypes.Contains(protoId))
                continue;

            count++;

            if (count >= component.MaxAlivePerPrototype)
                return true;
        }

        return false;
    }

    // Blocks spawning when a living humanoid or a same-prototype mob is within SpawnBlockRange (skipped when IgnoreSpawnBlock).
    private bool ShouldBlockSpawn(EntityUid uid, TimedSpawnerComponent component)
    {
        if (component.IgnoreSpawnBlock)
            return false;

        if (!_xformQuery.TryGetComponent(uid, out var xform) || xform.MapUid == null)
            return true;

        var mapPos = _transform.GetMapCoordinates(uid, xform: xform);

        foreach (var entity in _lookup.GetEntitiesInRange(mapPos, SpawnBlockRange))
        {
            if (!Exists(entity) || entity == uid)
                continue;

            if (TryComp(entity, out MobStateComponent? mob) &&
                (mob.CurrentState == MobState.Alive || mob.CurrentState == MobState.Critical))
            {
                if (HasComp<HumanoidProfileComponent>(entity))
                {
                    if (!TryComp<SSDIndicatorComponent>(entity, out var ssd) || !ssd.IsSSD)
                        return true;
                    continue;
                }

                if (TryComp(entity, out MetaDataComponent? meta) &&
                    meta.EntityPrototype?.ID is { } prototypeId &&
                    component.Prototypes.Contains(prototypeId))
                    return true;
            }
        }

        return false;
    }
}
