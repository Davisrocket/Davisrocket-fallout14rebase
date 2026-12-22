// #Cythisiax Edited - ported onto Wizden: spawns on RoundStartingEvent (Wizden has no RoundStartedEvent), GameMapPrototype lives in Content.Shared.Maps,
// prototype ids are ProtoId/EntProtoId fields, and the expedition entrance call is gone (N14ExpeditionEntranceSpawnerSystem runs on its own round-start handler)
using Content.Server._ft14.WastelandMap;
using Content.Server.GameTicking;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Events;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ft14.MaterialExtractor;

/// <summary>
/// Creates the single round-scoped Seismic Material Extractor on Wendover.
/// Placement is deliberately data-independent: it examines the loaded grid rather
/// than relying on a serialized map marker.
/// </summary>
public sealed partial class MaterialExtractorSpawnerSystem : EntitySystem
{
    // #Cythisiax Changed - Mohave Valley gets extractors and expedition entrances the same as Wendover
    private static readonly HashSet<string> WendoverGameMaps = ["Wendover", "Mohave"];
    private static readonly EntProtoId ExtractorPrototype = "N14SeismicMaterialExtractor";
    // #Cythisiax Fixed - migration.yml turns the numbered boulders on maps into FloraRockSolid, so the extractor never found one
    private static readonly HashSet<EntProtoId> BoulderPrototypes = ["FloraRockSolid", "FloraRockSolid01", "FloraRockSolid02", "FloraRockSolid03"];
    private static readonly Vector2i[] AdjacentOffsets =
    [
        new(-1, -1), new(0, -1), new(1, -1), new(-1, 0),
        new(1, 0), new(-1, 1), new(0, 1), new(1, 1),
    ];
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private WastelandMapSystem _tacticalMap = default!;

    private readonly Dictionary<MapId, string> _wendoverMaps = []; // #Cythisiax Edited - keeps the game map id for the tactical map edge check
    private ISawmill _log = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<PostGameMapLoad>(OnPostGameMapLoad);
        // #Cythisiax Edited - RoundStartingEvent comes after the maps are loaded and before the map is initialised, so the extractor's MapInit rolls its deposit quality normally
        SubscribeLocalEvent<RoundStartingEvent>(OnRoundStarting);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        _log = Logger.GetSawmill("material_extractor");
    }

    private void OnPostGameMapLoad(PostGameMapLoad ev)
    {
        if (WendoverGameMaps.Contains(ev.GameMap.ID)) // #Cythisiax Changed - also Mohave Valley
            _wendoverMaps[ev.Map] = ev.GameMap.ID;
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _wendoverMaps.Clear();
    }

    private void OnRoundStarting(RoundStartingEvent ev)
    {
        foreach (var (mapId, gameMapId) in _wendoverMaps)
            TrySpawnForMap(mapId, gameMapId);
    }

    private void TrySpawnForMap(MapId mapId, string gameMapId)
    {
        if (!TryGetWendoverGrid(mapId, out var gridUid, out var grid))
        {
            _log.Warning($"Unable to find a grid on Wendover map {mapId}; skipping material extractor.");
            return;
        }

        // No terrain gate: pick a real boulder and put the landmark beside it.
        var rockCandidates = new List<Vector2i>();
        // #Cythisiax Fixed - the map is still paused this early and the plain query skips paused things, so nothing ever spawned
        var transforms = AllEntityQuery<TransformComponent, MetaDataComponent>();
        while (transforms.MoveNext(out var uid, out var xform, out var meta))
        {
            if (xform.GridUid != gridUid || meta.EntityPrototype is not { } proto || !BoulderPrototypes.Contains(proto.ID))
                continue;

            // #Cythisiax Fixed - boulders past the edge of the map picture put the extractor where no map shows it
            if (!_tacticalMap.IsOnTacticalMap(gameMapId, _transform.GetWorldPosition(xform)))
                continue;

            rockCandidates.Add(_map.CoordinatesToTile(gridUid, grid, xform.Coordinates));
        }

        if (rockCandidates.Count == 0)
        {
            _log.Warning($"No solid boulders were found on Wendover map {mapId}; skipping material extractor.");
            return;
        }

        var rockTile = rockCandidates[_random.Next(rockCandidates.Count)];
        var tile = rockTile + AdjacentOffsets[_random.Next(AdjacentOffsets.Length)];
        var extractor = Spawn(ExtractorPrototype, _map.GridTileToLocal(gridUid, grid, tile));
        // Round-start landmarks are spawned directly rather than placed by a player,
        // so anchor them here to satisfy the portable-generator start path.
        _transform.AnchorEntity(extractor, Transform(extractor));
        _log.Info($"Spawned the round's material extractor at {tile} beside boulder {rockTile} on Wendover map {mapId}.");
    }

    private bool TryGetWendoverGrid(MapId mapId, out EntityUid gridUid, out MapGridComponent grid)
    {
        var query = AllEntityQuery<MapGridComponent, TransformComponent>(); // #Cythisiax Fixed - the map is still paused
        while (query.MoveNext(out var uid, out var candidate, out var xform))
        {
            if (xform.MapID != mapId)
                continue;

            gridUid = uid;
            grid = candidate;
            return true;
        }

        gridUid = default;
        grid = default!;
        return false;
    }
}
