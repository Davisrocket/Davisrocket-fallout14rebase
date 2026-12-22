using Content.Server._ft14.WastelandMap;
using Content.Server.GameTicking;
using Content.Server.Maps;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Events; // #Cythisiax Fixed - missing using
using Content.Shared._ft14.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server._ft14.Expeditions;

/// <summary>
/// Places round-scoped, mystery expedition entrances on every loaded game map.
/// Each entrance is placed beside a distinct authored tree stump, using the
/// same landmark-adjacent approach as the seismic material extractor.
/// </summary>
public sealed partial class N14ExpeditionEntranceSpawnerSystem : EntitySystem
{
    private const int EntrancesPerMap = 2; // #Cythisiax Changed - two underground site entrances a map instead of three
    private static readonly HashSet<string> StumpPrototypes =
    [
        "FloraTreeStump",
        "FloraTreeStumpConifer",
    ];

    private static readonly string[] EntrancePrototypes =
    [
        "N14ExpeditionEntranceSquareLadder",
        "N14ExpeditionEntranceManhole",
        "N14ExpeditionEntranceBunker",
        "N14ExpeditionEntranceBoardedWell",
    ];

    private static readonly Vector2i[] AdjacentOffsets =
    [
        new(-1, -1), new(0, -1), new(1, -1), new(-1, 0),
        new(1, 0), new(-1, 1), new(0, 1), new(1, 1),
    ];

    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private WastelandMapSystem _tacticalMap = default!;

    private readonly Dictionary<MapId, string> _loadedGameMaps = []; // #Cythisiax Edited - keeps the game map id for the tactical map edge check
    private readonly HashSet<MapId> _spawnedMaps = [];
    private bool _enabled;
    private ISawmill _log = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<PostGameMapLoad>(OnPostGameMapLoad);
        SubscribeLocalEvent<RoundStartingEvent>(OnRoundStarted); // #Cythisiax Fixed - Wizden has no RoundStartedEvent; RoundStartingEvent fires after LoadMaps
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        Subs.CVar(_config, ExpeditionCVars.Enabled, enabled => _enabled = enabled, true);
        _log = Logger.GetSawmill("expedition_entrances");
    }

    private void OnPostGameMapLoad(PostGameMapLoad ev)
    {
        _loadedGameMaps[ev.Map] = ev.GameMap.ID;

        // Some game maps finish loading after RoundStartingEvent. Handle both
        // event orders so every round map receives entrances exactly once.
        if (_gameTicker.RunLevel == GameRunLevel.InRound)
            EnsureEntrancesForMap(ev.Map);
    }

    private void OnRoundStarted(RoundStartingEvent ev)
    {
        foreach (var mapId in _loadedGameMaps.Keys)
            EnsureEntrancesForMap(mapId);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _loadedGameMaps.Clear();
        _spawnedMaps.Clear();
    }

    /// <summary>
    /// Ensures a loaded game map has its round-scoped expedition entrances.
    /// Public so other proven round landmark spawners can enforce the same
    /// invariant without duplicating placement or creating extra entrances.
    /// </summary>
    public void EnsureEntrancesForMap(MapId mapId)
    {
        if (!_enabled)
            return;

        if (_spawnedMaps.Contains(mapId))
            return;

        if (TrySpawnForMap(mapId))
            _spawnedMaps.Add(mapId);
    }

    private bool TrySpawnForMap(MapId mapId)
    {
        if (!TryGetMapGrid(mapId, out var gridUid, out var grid))
        {
            _log.Warning($"No grid found on game map {mapId}; skipping expedition entrances.");
            return false;
        }

        var stumps = GetStumps(gridUid, _loadedGameMaps.GetValueOrDefault(mapId));
        _random.Shuffle(stumps);
        // A landmark may anchor only one entrance. The cap keeps small maps from
        // reusing a stump solely to force the normal three-entrance target.
        var desiredEntrances = Math.Min(EntrancesPerMap, stumps.Count);

        var usedStumps = new HashSet<EntityUid>();
        var usedTiles = new HashSet<Vector2i>(); // #Cythisiax Added - stops two entrances landing on the same tile
        var placed = 0;
        foreach (var stump in stumps)
        {
            if (placed >= desiredEntrances)
                break;

            if (!usedStumps.Add(stump))
                continue;

            // #Cythisiax Changed - try the eight neighbours in random order and take the first one that is real floor with nothing anchored on it
            var stumpTile = _map.CoordinatesToTile(gridUid, grid, Transform(stump).Coordinates);
            var offsets = new List<Vector2i>(AdjacentOffsets);
            _random.Shuffle(offsets);

            Vector2i? chosenTile = null;
            foreach (var offset in offsets)
            {
                var candidate = stumpTile + offset;
                if (usedTiles.Contains(candidate))
                    continue;

                if (!_map.TryGetTileRef(gridUid, grid, candidate, out var tileRef) || tileRef.Tile.IsEmpty)
                    continue;

                var blocked = false;
                var anchored = _map.GetAnchoredEntities(gridUid, grid, candidate);
                while (anchored.MoveNext())
                {
                    blocked = true;
                    break;
                }

                if (blocked)
                    continue;

                chosenTile = candidate;
                break;
            }

            // #Cythisiax Added - no free tile beside this stump so skip it and try the next one
            if (chosenTile == null)
            {
                _log.Info($"Skipped stump {ToPrettyString(stump)} on game map {mapId} because no neighbouring tile was free.");
                continue;
            }

            var tile = chosenTile.Value;
            usedTiles.Add(tile);
            var entrance = Spawn(_random.Pick(EntrancePrototypes), _map.GridTileToLocal(gridUid, grid, tile));
            //_transform.AnchorEntity(entrance, Transform(entrance)); U DONT NEED TO ANCHOR THIS CYNTHESSA ELLIOT!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!
            placed++;
            _log.Info($"Spawned expedition entrance {MetaData(entrance).EntityPrototype?.ID} at {tile} beside {ToPrettyString(stump)} on game map {mapId}.");
        }

        _log.Info($"Expedition entrance placement on game map {mapId}: found {stumps.Count} stump(s), placed {placed}/{desiredEntrances} entrance(s).");
        return placed > 0;
    }

    private List<EntityUid> GetStumps(EntityUid gridUid, string? gameMapId)
    {
        var stumps = new List<EntityUid>();
        // #Cythisiax Fixed - the map is still paused this early and the plain query skips paused things, so nothing ever spawned
        var query = AllEntityQuery<TransformComponent>();
        while (query.MoveNext(out var uid, out var xform))
        {
            if (xform.GridUid != gridUid || MetaData(uid).EntityPrototype?.ID is not { } prototype)
                continue;

            if (!StumpPrototypes.Contains(prototype))
                continue;

            // #Cythisiax Fixed - stumps past the edge of the map picture put entrances where no map shows them
            if (gameMapId == null || _tacticalMap.IsOnTacticalMap(gameMapId, _transform.GetWorldPosition(xform)))
                stumps.Add(uid);
        }
        return stumps;
    }

    private bool TryGetMapGrid(MapId mapId, out EntityUid gridUid, out MapGridComponent grid)
    {
        // Match the material extractor exactly: the first grid belonging to
        // the requested game map is the surface grid to use.
        var query = AllEntityQuery<MapGridComponent, TransformComponent>(); // #Cythisiax Fixed - the map is still paused
        while (query.MoveNext(out var candidate, out var candidateGrid, out var xform))
        {
            if (xform.MapID != mapId)
                continue;

            gridUid = candidate;
            grid = candidateGrid;
            return true;
        }

        gridUid = default;
        grid = default!;
        return false;
    }
}
