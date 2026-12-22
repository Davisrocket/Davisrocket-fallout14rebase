// #Misfits Add - Server system for the Persistent Entity Spawn, Tile Spawn, and Decal Spawn features.
// Entities, tiles, and decals placed through the Persistent Spawn Menus are saved to
// the database and automatically re-spawned/replaced every round start.
// Erasing a persistent entity (from either spawn panel) removes its database entry.
// #Cythisiax Edited - ported onto Wizden: RoundStartingEvent + ServerGameTicker.DefaultMap instead of the fork's RoundStartedEvent
// and "first map found", no blocking wait on the database load, and the old JSON-to-database migration is dropped.
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Server.Decals;
using Content.Server.GameTicking;
using Content.Shared._ft14.PersistentSpawn;
using Content.Shared.Administration;
using Content.Shared.Decals;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Events;
using Robust.Shared.Map;
using Robust.Shared.Placement;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.PersistentSpawn;

/// <summary>
/// Manages the lifecycle of persistent entities, tiles and decals:
/// spawn on admin request, persist to database, re-spawn on round start, remove on erase.
/// All records belong to the game's main map (<see cref="ServerGameTicker.DefaultMap"/>); placing on any other map is refused,
/// because the stored coordinates carry no map and would otherwise come back on the wrong one.
/// </summary>
public sealed partial class MisfitsPersistentSpawnSystem : EntitySystem // #Cythisiax Edited - partial (RA0049)
{
    // #Cythisiax Edited - non-readonly [Dependency] fields (RA0051), one map system, shared transform system
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private ITileDefinitionManager _tileDefinitionManager = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private SharedTransformSystem _transformSystem = default!;
    // #Misfits Add - DecalSystem for placing/removing decals server-side
    [Dependency] private DecalSystem _decalSystem = default!;

    private ISawmill _log = default!;

    /// <summary>All persistent entity records, keyed by unique persistence ID.</summary>
    private readonly Dictionary<string, PersistentEntity> _entityRecords = new();

    /// <summary>All persistent tile records, keyed by unique persistence ID.</summary>
    private readonly Dictionary<string, PersistentTile> _tileRecords = new();

    // #Misfits Add - all persistent decal records, keyed by unique persistence ID
    private readonly Dictionary<string, PersistentDecal> _decalRecords = new();

    /// <summary>
    /// Reverse lookup: spawned EntityUid → persistence ID.
    /// Only valid for entities alive this round.
    /// </summary>
    private readonly Dictionary<EntityUid, string> _uidToPersistenceId = new();

    // #Misfits Tweak - Batch spawn queue: entity re-spawns are spread across ticks at round start
    // to prevent a single-frame TPS spike when Wendover has many persistent entities.
    private readonly Queue<(string Id, PersistentEntity Record, MapId TargetMap)> _spawnQueue = new();
    private const int SpawnBatchSize = 50;

    // #Cythisiax Edited - the fork blocked the main thread on the database load at round start. The load resumes on the
    // main thread, so blocking on it can deadlock. Instead a round start that beats the load is remembered
    // and the restore runs the moment the load is done.
    private bool _loaded;
    private MapId? _pendingRestoreMap;

    public override void Initialize()
    {
        base.Initialize();

        _log = Logger.GetSawmill("persistent_spawn");

        // Load records from database into in-memory dictionaries.
        LoadAllRecordsAsync();

        // Listen for round start to re-spawn all persistent entities, tiles, and decals
        // #Cythisiax Edited - Wizden has no RoundStartedEvent. RoundStartingEvent comes after the maps are loaded and before the map is initialized
        SubscribeLocalEvent<RoundStartingEvent>(OnRoundStarting);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundCleanup);

        // Listen for network requests from admin clients
        SubscribeNetworkEvent<PersistentSpawnRequestEvent>(OnSpawnRequest);
        SubscribeNetworkEvent<PersistentEraseRequestEvent>(OnEraseRequest);
        SubscribeNetworkEvent<PersistentTileSpawnRequestEvent>(OnTileSpawnRequest);
        // #Misfits Add - decal spawn/erase network subscriptions
        SubscribeNetworkEvent<PersistentDecalSpawnRequestEvent>(OnDecalSpawnRequest);
        SubscribeNetworkEvent<PersistentDecalEraseRequestEvent>(OnDecalEraseRequest);

        // Catch erase from the standard Entity Spawn Panel (engine placement manager)
        SubscribeLocalEvent<PlacementEntityEvent>(OnPlacementEntityEvent);
    }

    // ── Round start: re-spawn all saved entities ───────────────────────────────

    private void OnRoundCleanup(RoundRestartCleanupEvent ev)
    {
        // #Cythisiax Added - the old round's map and everything on it is gone
        _spawnQueue.Clear();
        _uidToPersistenceId.Clear();
        _pendingRestoreMap = null;
    }

    private void OnRoundStarting(RoundStartingEvent ev)
    {
        _spawnQueue.Clear();
        _uidToPersistenceId.Clear();
        // NOTE: Do NOT reload records from DB here.
        // In-memory dictionaries are always kept in sync by spawn/erase handlers,
        // and Initialize() loads from DB on server startup.

        var targetMap = _ticker.DefaultMap;
        if (targetMap == MapId.Nullspace || !_mapSystem.MapExists(targetMap))
        {
            _log.Warning("No valid main map found for persistent respawn.");
            return;
        }

        if (!_loaded)
        {
            // The load is still running. It restores when it is done.
            _pendingRestoreMap = targetMap;
            _log.Info("Persistent records are still loading, the restore will run when they are in.");
            return;
        }

        RestoreAll(targetMap);
    }

    private void RestoreAll(MapId targetMap)
    {
        // ── Respawn persistent entities ────────────────────────────────────────
        // #Misfits Tweak - Enqueue instead of spawning synchronously; Update() drains the queue
        // at SpawnBatchSize entities/tick to avoid a round-start TPS spike on large Wendover saves.
        foreach (var (id, record) in _entityRecords)
        {
            if (!_prototypeManager.HasIndex<EntityPrototype>(record.PrototypeId))
            {
                _log.Warning($"Persistent entity prototype '{record.PrototypeId}' no longer exists — skipping (ID {id}).");
                continue;
            }

            _spawnQueue.Enqueue((id, record, targetMap));
        }

        _log.Info($"Queued {_spawnQueue.Count} persistent entities for batch spawning.");

        // ── Respawn persistent tiles ───────────────────────────────────────────
        var tilesPlaced = 0;
        foreach (var (id, tileRec) in _tileRecords)
        {
            if (!_tileDefinitionManager.TryGetDefinition(tileRec.TileDefName, out var tileDef))
            {
                _log.Warning($"Persistent tile def '{tileRec.TileDefName}' no longer exists — skipping (ID {id}).");
                continue;
            }

            var mapCoords = new MapCoordinates(new Vector2(tileRec.X, tileRec.Y), targetMap);
            if (!_mapSystem.TryFindGridAt(mapCoords, out var gridUid, out var grid))
                continue;

            var tilePos = _mapSystem.WorldToTile(gridUid, grid, mapCoords.Position);
            _mapSystem.SetTile(gridUid, grid, tilePos, new Tile(tileDef.TileId, rotationMirroring: (byte) tileRec.RotationMirroring));
            tilesPlaced++;
        }

        _log.Info($"Restored {tilesPlaced} persistent tiles.");

        // ── Restore persistent decals ──────────────────────────────────────────
        var decalsPlaced = 0;
        foreach (var (id, rec) in _decalRecords)
        {
            if (!_prototypeManager.HasIndex<DecalPrototype>(rec.DecalId))
            {
                _log.Warning($"Persistent decal prototype '{rec.DecalId}' no longer exists — skipping (ID {id}).");
                continue;
            }

            var mapCoords = new MapCoordinates(new Vector2(rec.X, rec.Y), targetMap);
            if (!_mapSystem.TryFindGridAt(mapCoords, out var gridUid, out _))
                continue;

            // Convert world → local grid position for EntityCoordinates
            var invMatrix = _transformSystem.GetInvWorldMatrix(gridUid);
            var localPos = Vector2.Transform(mapCoords.Position, invMatrix);
            var entityCoords = new EntityCoordinates(gridUid, localPos);

            _decalSystem.TryAddDecal(rec.DecalId, entityCoords, out _, UnpackColor(rec.ColorArgb), Angle.FromDegrees(rec.Rotation), rec.ZIndex, rec.Cleanable);
            decalsPlaced++;
        }

        _log.Info($"Restored {decalsPlaced} persistent decals.");
    }

    // ── Batch-tick entity spawn draining ──────────────────────────────────────

    // #Misfits Tweak - Dequeue and spawn up to SpawnBatchSize entities per game tick.
    // Tiles and decals are cheap and remain synchronous in RestoreAll.
    public override void Update(float frameTime)
    {
        if (_spawnQueue.Count == 0)
            return;

        var spawned = 0;
        while (_spawnQueue.Count > 0 && spawned < SpawnBatchSize)
        {
            var (id, record, targetMap) = _spawnQueue.Dequeue();

            // #Cythisiax Added - the map can be gone if the round ended while the queue was draining
            if (!_mapSystem.MapExists(targetMap))
                continue;

            var coords = new MapCoordinates(new Vector2(record.X, record.Y), targetMap);
            var rotation = Angle.FromDegrees(record.RotationDegrees);

            var uid = EntityManager.SpawnEntity(record.PrototypeId, coords);
            _transformSystem.SetWorldRotation(uid, rotation);

            var comp = EnsureComp<MisfitsPersistentEntityComponent>(uid);
            comp.PersistenceId = id;
            _uidToPersistenceId[uid] = id;
            spawned++;
        }

        if (_spawnQueue.Count == 0)
            _log.Info($"Batch spawn complete: all persistent entities respawned ({spawned} final tick).");
    }

    // ── Spawn request from Persistent Entity Spawn Menu ────────────────────────

    private void OnSpawnRequest(PersistentSpawnRequestEvent msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!_adminManager.HasAdminFlag(session, AdminFlags.Server))
        {
            _log.Warning($"{session.Name} lacks Server flag for persistent entity spawn.");
            return;
        }

        // #Cythisiax Fixed - nettrust audit: NaN or Infinity must never reach the database or the world
        if (!float.IsFinite(msg.X) || !float.IsFinite(msg.Y) || !double.IsFinite(msg.Rotation))
        {
            _log.Warning($"{session.Name} sent a non-finite position in a persistent entity spawn request.");
            return;
        }

        if (!_prototypeManager.HasIndex<EntityPrototype>(msg.PrototypeId))
        {
            _log.Warning($"Invalid prototype '{msg.PrototypeId}' in persistent spawn request from {session.Name}.");
            return;
        }

        if (!TryGetMainMap(session, out var mapId))
            return;

        var coords = new MapCoordinates(new Vector2(msg.X, msg.Y), mapId);
        var rotation = new Angle(msg.Rotation);

        var uid = EntityManager.SpawnEntity(msg.PrototypeId, coords);
        _transformSystem.SetWorldRotation(uid, rotation);

        // Generate a unique persistence ID and tag the entity
        var persistenceId = Guid.NewGuid().ToString();
        var comp = EnsureComp<MisfitsPersistentEntityComponent>(uid);
        comp.PersistenceId = persistenceId;

        _uidToPersistenceId[uid] = persistenceId;

        // Save the record
        var record = new PersistentEntity
        {
            PersistenceId = persistenceId,
            PrototypeId = msg.PrototypeId,
            X = msg.X,
            Y = msg.Y,
            RotationDegrees = rotation.Degrees,
            SpawnedBy = session.Name,
        };
        _entityRecords[persistenceId] = record;

        SaveToDb(_db.UpsertPersistentEntityAsync(record), "save persistent entity " + persistenceId);
        _log.Info($"Persistent entity '{msg.PrototypeId}' spawned by {session.Name} at ({msg.X:F1}, {msg.Y:F1}). ID: {persistenceId}");
    }

    // ── Tile spawn request from Persistent Tile Spawn Menu ─────────────────────

    private void OnTileSpawnRequest(PersistentTileSpawnRequestEvent msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!_adminManager.HasAdminFlag(session, AdminFlags.Server))
        {
            _log.Warning($"{session.Name} lacks Server flag for persistent tile spawn.");
            return;
        }

        // #Cythisiax Fixed - nettrust audit: NaN or Infinity must never reach the database or the world
        if (!float.IsFinite(msg.X) || !float.IsFinite(msg.Y))
        {
            _log.Warning($"{session.Name} sent a non-finite position in a persistent tile spawn request.");
            return;
        }

        if (!_tileDefinitionManager.TryGetDefinition(msg.TileDefName, out var tileDef))
        {
            _log.Warning($"Invalid tile def '{msg.TileDefName}' in persistent tile spawn request from {session.Name}.");
            return;
        }

        if (!TryGetMainMap(session, out var mapId))
            return;

        var mapCoords = new MapCoordinates(new Vector2(msg.X, msg.Y), mapId);

        if (!_mapSystem.TryFindGridAt(mapCoords, out var gridUid, out var grid))
        {
            _log.Warning($"No grid found at ({msg.X:F1}, {msg.Y:F1}) for persistent tile spawn by {session.Name}.");
            return;
        }

        var tilePos = _mapSystem.WorldToTile(gridUid, grid, mapCoords.Position);
        _mapSystem.SetTile(gridUid, grid, tilePos, new Tile(tileDef.TileId, rotationMirroring: msg.RotationMirroring));

        // Remove any existing persistent tile records at this grid position (deduplication + erase support).
        var toRemove = _tileRecords
            .Where(kvp =>
            {
                var recMapCoords = new MapCoordinates(new Vector2(kvp.Value.X, kvp.Value.Y), mapId);
                if (!_mapSystem.TryFindGridAt(recMapCoords, out var recGridUid, out var recGrid))
                    return false;
                if (recGridUid != gridUid)
                    return false;
                return _mapSystem.WorldToTile(recGridUid, recGrid, recMapCoords.Position) == tilePos;
            })
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var id in toRemove)
            _tileRecords.Remove(id);

        // If we're placing "Space" (tile 0), that's an erase — don't create a new record.
        if (tileDef.TileId == 0)
        {
            if (toRemove.Count > 0)
            {
                SaveToDb(_db.RemovePersistentTilesAsync(toRemove), "remove persistent tiles");
                _log.Info($"Erased {toRemove.Count} persistent tile record(s) at ({msg.X:F1}, {msg.Y:F1}) by {session.Name}.");
            }
            return;
        }

        var persistenceId = Guid.NewGuid().ToString();
        var record = new PersistentTile
        {
            PersistenceId = persistenceId,
            TileDefName = msg.TileDefName,
            X = msg.X,
            Y = msg.Y,
            RotationMirroring = msg.RotationMirroring,
            SpawnedBy = session.Name,
        };
        _tileRecords[persistenceId] = record;

        // Remove old records from DB and upsert the new tile
        if (toRemove.Count > 0)
            SaveToDb(_db.RemovePersistentTilesAsync(toRemove), "remove replaced persistent tiles");
        SaveToDb(_db.UpsertPersistentTileAsync(record), "save persistent tile " + persistenceId);
        _log.Info($"Persistent tile '{msg.TileDefName}' placed by {session.Name} at ({msg.X:F1}, {msg.Y:F1}). ID: {persistenceId}");
    }

    // ── Decal spawn request from Persistent Decal Spawn Menu ─────────────────────

    private void OnDecalSpawnRequest(PersistentDecalSpawnRequestEvent msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!_adminManager.HasAdminFlag(session, AdminFlags.Server))
        {
            _log.Warning($"{session.Name} lacks Server flag for persistent decal spawn.");
            return;
        }

        // #Cythisiax Fixed - nettrust audit: NaN or Infinity must never reach the database or the world
        if (!float.IsFinite(msg.X) || !float.IsFinite(msg.Y) || !float.IsFinite(msg.Rotation))
        {
            _log.Warning($"{session.Name} sent a non-finite position in a persistent decal spawn request.");
            return;
        }

        if (!_prototypeManager.HasIndex<DecalPrototype>(msg.DecalId))
        {
            _log.Warning($"Invalid decal prototype '{msg.DecalId}' in persistent decal spawn request from {session.Name}.");
            return;
        }

        if (!TryGetMainMap(session, out var mapId))
            return;

        var mapCoords = new MapCoordinates(new Vector2(msg.X, msg.Y), mapId);

        if (!_mapSystem.TryFindGridAt(mapCoords, out var gridUid, out _))
        {
            _log.Warning($"No grid found at ({msg.X:F1}, {msg.Y:F1}) for persistent decal spawn by {session.Name}.");
            return;
        }

        // Convert world → local grid position
        var invMatrix = _transformSystem.GetInvWorldMatrix(gridUid);
        var localPos = Vector2.Transform(mapCoords.Position, invMatrix);
        var entityCoords = new EntityCoordinates(gridUid, localPos);

        if (!_decalSystem.TryAddDecal(msg.DecalId, entityCoords, out _, UnpackColor(msg.ColorArgb), Angle.FromDegrees(msg.Rotation), msg.ZIndex, msg.Cleanable))
        {
            _log.Warning($"Failed to place persistent decal '{msg.DecalId}' at ({msg.X:F1}, {msg.Y:F1}) for {session.Name}.");
            return;
        }

        // Save record
        var persistenceId = Guid.NewGuid().ToString();
        var record = new PersistentDecal
        {
            PersistenceId = persistenceId,
            DecalId = msg.DecalId,
            X = msg.X,
            Y = msg.Y,
            Rotation = msg.Rotation,
            ColorArgb = msg.ColorArgb,
            ZIndex = msg.ZIndex,
            Cleanable = msg.Cleanable,
            SpawnedBy = session.Name,
        };
        _decalRecords[persistenceId] = record;

        SaveToDb(_db.UpsertPersistentDecalAsync(record), "save persistent decal " + persistenceId);
        _log.Info($"Persistent decal '{msg.DecalId}' placed by {session.Name} at ({msg.X:F1}, {msg.Y:F1}). ID: {persistenceId}");
    }

    // ── Decal erase request from Persistent Decal Spawn Menu ───────────────────

    private void OnDecalEraseRequest(PersistentDecalEraseRequestEvent msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!_adminManager.HasAdminFlag(session, AdminFlags.Server))
            return;

        // #Cythisiax Fixed - nettrust audit: no NaN or Infinity positions
        if (!float.IsFinite(msg.X) || !float.IsFinite(msg.Y))
            return;

        var adminEntity = session.AttachedEntity;
        if (adminEntity == null)
            return;

        var mapId = Transform(adminEntity.Value).MapID;
        var mapCoords = new MapCoordinates(new Vector2(msg.X, msg.Y), mapId);

        if (!_mapSystem.TryFindGridAt(mapCoords, out var gridUid, out _))
            return;

        // Convert world → local grid position for GetDecalsInRange
        var invMatrix = _transformSystem.GetInvWorldMatrix(gridUid);
        var localPos = Vector2.Transform(mapCoords.Position, invMatrix);

        // Remove all live decals in the area (matches vanilla right-click erase behavior)
        foreach (var (decalId, _) in _decalSystem.GetDecalsInRange(gridUid, localPos))
            _decalSystem.RemoveDecal(gridUid, decalId);

        // Persistent records only exist for the main map, so a right click anywhere else must not touch them.
        if (mapId != _ticker.DefaultMap)
            return;

        // Remove any persistent records whose world position falls within the erase radius
        var erasePos = new Vector2(msg.X, msg.Y);
        var toRemove = _decalRecords
            .Where(kvp => Vector2.Distance(new Vector2(kvp.Value.X, kvp.Value.Y), erasePos) < 0.75f)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var id in toRemove)
            _decalRecords.Remove(id);

        if (toRemove.Count > 0)
        {
            SaveToDb(_db.RemovePersistentDecalsAsync(toRemove), "remove persistent decals");
            _log.Info($"Erased {toRemove.Count} persistent decal record(s) near ({msg.X:F1}, {msg.Y:F1}) by {session.Name}.");
        }
    }

    // ── Erase request from Persistent Entity Spawn Menu ────────────────────────

    private void OnEraseRequest(PersistentEraseRequestEvent msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!_adminManager.HasAdminFlag(session, AdminFlags.Server))
            return;

        var uid = GetEntity(msg.Target);
        if (!Exists(uid))
            return;

        RemovePersistentRecord(uid);
        QueueDel(uid); // #Misfits Fix - Deferred delete prevents broadphase corruption if physics system is mid-iteration.
    }

    // ── Standard erase from the engine's PlacementManager ──────────────────────

    private void OnPlacementEntityEvent(PlacementEntityEvent args)
    {
        if (args.PlacementEventAction != PlacementEventAction.Erase)
            return;

        // If the entity being erased is a persistent entity, remove its record
        // #Cythisiax Edited - engine 299 sends every erased entity in one event (Entities) instead of one EditedEntity
        foreach (var change in args.Entities)
            RemovePersistentRecord(change.Entity);
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    /// <summary>
    /// #Cythisiax Added - the map the session's admin stands on, if it is the main map. Persistent records carry no map id,
    /// so anything placed elsewhere (side maps, sky maps) would come back on the main map at the wrong place.
    /// </summary>
    private bool TryGetMainMap(ICommonSession session, out MapId mapId)
    {
        mapId = MapId.Nullspace;

        var adminEntity = session.AttachedEntity;
        if (adminEntity == null)
            return false;

        mapId = Transform(adminEntity.Value).MapID;
        if (mapId == _ticker.DefaultMap)
            return true;

        _log.Warning($"{session.Name} tried a persistent placement on map {mapId}, which is not the main map.");
        _chat.DispatchServerMessage(session, Loc.GetString("persistent-spawn-wrong-map"));
        return false;
    }

    private static Color UnpackColor(int colorArgb)
    {
        // Unpack ARGB int → Color
        var argb = (uint) colorArgb;
        return new Color(
            ((argb >> 16) & 0xFF) / 255f,
            ((argb >> 8) & 0xFF) / 255f,
            (argb & 0xFF) / 255f,
            ((argb >> 24) & 0xFF) / 255f);
    }

    /// <summary>
    /// #Cythisiax Added - database writes are fire and forget so a slow database never stalls the game thread,
    /// but a failed write is logged instead of being lost silently.
    /// </summary>
    private async void SaveToDb(Task task, string what)
    {
        try
        {
            await task;
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to {what}: {ex}");
        }
    }

    private void RemovePersistentRecord(EntityUid uid)
    {
        // Check by component first (works for current-round entities)
        if (TryComp<MisfitsPersistentEntityComponent>(uid, out var comp) &&
            !string.IsNullOrEmpty(comp.PersistenceId))
        {
            var persistenceId = comp.PersistenceId;
            if (_entityRecords.Remove(persistenceId))
            {
                _uidToPersistenceId.Remove(uid);
                SaveToDb(_db.RemovePersistentEntityAsync(persistenceId), "remove persistent entity " + persistenceId);
                _log.Info($"Removed persistent entity record '{persistenceId}'.");
            }
            return;
        }

        // Fallback: check the UID map (shouldn't normally be needed)
        if (_uidToPersistenceId.TryGetValue(uid, out var id))
        {
            _entityRecords.Remove(id);
            _uidToPersistenceId.Remove(uid);
            SaveToDb(_db.RemovePersistentEntityAsync(id), "remove persistent entity " + id);
            _log.Info($"Removed persistent entity record '{id}' (fallback lookup).");
        }
    }

    // ── Database persistence — load all on startup ────────────────────────────────
    // #Misfits Fix - one loader for all three tables. #Cythisiax Edited - it flips _loaded when done and runs a restore that was waiting for it.

    private async void LoadAllRecordsAsync()
    {
        _entityRecords.Clear();
        _tileRecords.Clear();
        _decalRecords.Clear();

        try
        {
            var entities = await _db.GetAllPersistentEntitiesAsync();
            foreach (var e in entities)
                _entityRecords[e.PersistenceId] = e;

            _log.Debug($"Loaded {_entityRecords.Count} persistent entity records from database.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to load persistent entity records: {ex}");
        }

        try
        {
            var tiles = await _db.GetAllPersistentTilesAsync();
            foreach (var t in tiles)
                _tileRecords[t.PersistenceId] = t;

            _log.Debug($"Loaded {_tileRecords.Count} persistent tile records from database.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to load persistent tile records: {ex}");
        }

        try
        {
            var decals = await _db.GetAllPersistentDecalsAsync();
            foreach (var d in decals)
                _decalRecords[d.PersistenceId] = d;

            _log.Debug($"Loaded {_decalRecords.Count} persistent decal records from database.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to load persistent decal records: {ex}");
        }

        _loaded = true;

        if (_pendingRestoreMap is { } map)
        {
            _pendingRestoreMap = null;
            if (_mapSystem.MapExists(map))
                RestoreAll(map);
        }
    }
}
