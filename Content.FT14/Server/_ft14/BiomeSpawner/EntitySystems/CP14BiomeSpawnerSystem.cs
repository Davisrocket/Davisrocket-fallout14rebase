/*
 * All right reserved to CrystallPunk.
 *
 * BUT this file is sublicensed under MIT License
 *
 */

// #Cythisiax Added - ported from fork CP14BiomeSpawnerSystem onto Wizden's BiomeSystem (Content.Server.Parallax)
// and Wizden's Entity<MapGridComponent> overloads. Missing biome templates are logged instead of throwing.
using System.Linq;
using System.Numerics;
using Content.Server._ft14.BiomeSpawner.Components;
using Content.Server.Decals;
using Content.Server.GameTicking;
using Content.Server.Parallax;
using Content.Shared.Parallax.Biomes;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ft14.BiomeSpawner.EntitySystems;

public sealed partial class CP14BiomeSpawnerSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private BiomeSystem _biome = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IRobustRandom _random = default!;

    private int _seed = 27;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundStartAttemptEvent>(OnRoundStartAttempt);
        SubscribeLocalEvent<CP14BiomeSpawnerComponent, MapInitEvent>(OnMapInit);
    }

    private void OnRoundStartAttempt(RoundStartAttemptEvent ev)
    {
        _seed = _random.Next(100000);
    }

    private void OnMapInit(Entity<CP14BiomeSpawnerComponent> ent, ref MapInitEvent args)
    {
        SpawnBiome(ent);
        QueueDel(ent);
    }

    private void SpawnBiome(Entity<CP14BiomeSpawnerComponent> ent)
    {
        if (!_proto.TryIndex(ent.Comp.Biome, out var biome))
        {
            Log.Error($"CP14BiomeSpawner {ToPrettyString(ent)} points at missing biome template {ent.Comp.Biome}");
            return;
        }

        var spawnerTransform = Transform(ent);
        if (spawnerTransform.GridUid is not { } gridUid)
            return;

        if (!TryComp<MapGridComponent>(gridUid, out var map))
            return;

        var grid = new Entity<MapGridComponent>(gridUid, map);
        var vec = _transform.GetGridOrMapTilePosition(ent);
        if (!_biome.TryGetTile(vec, biome.Layers, _seed, grid, out var tile))
            return;

        // Set new tile
        _maps.SetTile(gridUid, map, vec, tile.Value);
        var tileCenterVec = vec + map.TileSizeHalfVector;

        // Remove old decals
        var oldDecals = _decals.GetDecalsInRange(gridUid, tileCenterVec);
        foreach (var (id, _) in oldDecals)
        {
            _decals.RemoveDecal(gridUid, id);
        }

        // Add decals
        if (_biome.TryGetDecals(vec, biome.Layers, _seed, grid, out var decals))
        {
            foreach (var decal in decals)
            {
                _decals.TryAddDecal(decal.ID, new EntityCoordinates(gridUid, decal.Position), out _);
            }
        }

        // Remove entities
        var oldEntities = _lookup.GetEntitiesInRange(spawnerTransform.Coordinates, 0.48f);
        // TODO: Replace this with GetEntitiesInBox2
        foreach (var entToRemove in oldEntities.Concat(new[] { ent.Owner })) // Do not remove self
        {
            QueueDel(entToRemove);
        }

        if (_biome.TryGetEntity(vec, biome.Layers, tile.Value, _seed, grid, out var entityProto))
            Spawn(entityProto, new EntityCoordinates(gridUid, tileCenterVec));
    }
}
