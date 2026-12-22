// #Cythisiax Added - Reads the next round's map during the lobby so round start holds up the server for less time.
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.Shared.GameTicking; // #Cythisiax Edited - GameRunLevel lives in Shared on Wizden
using Content.Server.Maps;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Robust.Shared.ContentPack;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Maps;

/// <summary>
/// While players sit in the lobby, this reads the next game map and its upper and lower levels on a side thread.
/// Roof markers get pulled out on the way, they become bits in the grid's roof data instead of tens of thousands
/// of entities. When the round starts the game uses the copy that's already read. If it isn't there, or the map
/// changed, it just loads the normal way like before.
///
/// Everything else in the map still gets built in one go at round start, so players never spawn into a half
/// built town.
/// </summary>
public sealed partial class MapPreloadSystem : EntitySystem
{
    [Dependency] private IGameMapManager _gameMaps = default!;
    [Dependency] private IResourceManager _res = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedRoofSystem _roof = default!;

    private readonly Dictionary<ResPath, Task<PreparedMapFile?>> _pending = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);
    }

    private void OnRunLevelChanged(GameRunLevelChangedEvent ev)
    {
        if (ev.New == GameRunLevel.PreRoundLobby)
        {
            StartPreload();
            return;
        }

        // Once a round is going, anything not used at round start is just wasted memory.
        if (ev.New == GameRunLevel.InRound)
            _pending.Clear();
    }

    /// <summary>
    /// Starts reading the map the next round is most likely to use. If an admin picks a different map,
    /// the read copy just goes unused.
    /// </summary>
    private void StartPreload()
    {
        _pending.Clear();

        var map = _gameMaps.GetSelectedMap();
        if (map == null)
        {
            var eligible = _gameMaps.CurrentlyEligibleMaps().ToList();
            if (eligible.Count != 1)
                return;

            map = eligible[0];
        }

        var files = new List<ResPath> { map.MapPath };
        files.AddRange(map.MapsAbove);
        files.AddRange(map.MapsBelow);

        foreach (var file in files)
        {
            if (_pending.ContainsKey(file))
                continue;

            TextReader reader;
            try
            {
                reader = _res.ContentFileReadText(file.ToRootedPath());
            }
            catch (Exception e)
            {
                Log.Warning($"Could not open {file} to read ahead: {e.Message}");
                continue;
            }

            _pending[file] = Task.Run(() =>
            {
                using (reader)
                {
                    return MapFilePrep.Prepare(reader, splitPlain: false, pullRoofs: true);
                }
            });
        }

        Log.Info($"Reading {map.ID} ahead in the lobby, {_pending.Count} file(s)");
    }

    /// <summary>
    /// Takes the read ahead copy of a file, waiting for it if it's still being read. Null if there isn't one.
    /// </summary>
    private PreparedMapFile? Take(ResPath path)
    {
        if (!_pending.Remove(path, out var task))
            return null;

        try
        {
            // If the lobby was short this waits for the rest of the read, which is never slower than reading it here.
#pragma warning disable RA0004
            return task.Result;
#pragma warning restore RA0004
        }
        catch (Exception e)
        {
            Log.Error($"Reading {path} ahead failed, loading it the normal way: {e}");
            return null;
        }
    }

    /// <summary>
    /// Same as the map loader's TryLoadMapWithId, but uses the read ahead copy. False means there was no copy
    /// or it didn't load, and the caller should load it the normal way.
    /// </summary>
    public bool TryLoadMapWithId(MapId mapId, ResPath path, DeserializationOptions options, Vector2 offset, Angle rot,
        [NotNullWhen(true)] out Entity<MapComponent>? map,
        [NotNullWhen(true)] out HashSet<Entity<MapGridComponent>>? grids)
    {
        map = null;
        grids = null;

        // the normal loader throws on this, so leave it to the caller to hit that
        if (_map.MapExists(mapId))
            return false;

        if (Take(path) is not { } file)
            return false;

        var opts = new MapLoadOptions
        {
            Offset = offset,
            Rotation = rot,
            DeserializationOptions = options,
            ExpectedCategory = FileCategory.Map,
            ForceMapId = mapId,
        };
        if (!Load(path, file, opts, out var result))
            return false;

        if (!_map.TryGetMap(mapId, out var uid) || !TryComp(uid, out MapComponent? comp))
            return false;

        map = new Entity<MapComponent>(uid.Value, comp);
        ApplyRoofs(uid.Value, result, file);
        grids = result.Grids;
        return true;
    }

    /// <summary>
    /// Same as the map loader's TryLoadMap, but uses the read ahead copy. False means load it the normal way.
    /// </summary>
    public bool TryLoadMap(ResPath path,
        [NotNullWhen(true)] out Entity<MapComponent>? map,
        [NotNullWhen(true)] out HashSet<Entity<MapGridComponent>>? grids,
        DeserializationOptions? options = null,
        Vector2 offset = default,
        Angle rot = default)
    {
        map = null;
        grids = null;
        if (Take(path) is not { } file)
            return false;

        var opts = new MapLoadOptions
        {
            Offset = offset,
            Rotation = rot,
            DeserializationOptions = options ?? DeserializationOptions.Default,
            ExpectedCategory = FileCategory.Map,
        };
        if (!Load(path, file, opts, out var result))
            return false;

        if (result.Maps.Count != 1)
        {
            _loader.Delete(result);
            return false;
        }

        map = result.Maps.First();
        ApplyRoofs(map.Value.Owner, result, file);
        grids = result.Grids;
        return true;
    }

    private bool Load(ResPath path, PreparedMapFile file, MapLoadOptions opts, [NotNullWhen(true)] out LoadResult? result)
    {
        var watch = Stopwatch.StartNew();
        if (!_loader.TryLoadGeneric(file.Skeleton, path.ToString(), out result, opts))
        {
            Log.Error($"Read ahead copy of {path} didn't load");
            return false;
        }

        Log.Info($"Loaded {path} from the lobby read in {watch.Elapsed.TotalSeconds:F1}s, {file.RoofTiles.Count} roof markers turned into roof data");
        return true;
    }

    private void ApplyRoofs(EntityUid mapUid, LoadResult result, PreparedMapFile file)
    {
        var target = mapUid;
        if (!file.PlainOnMap)
        {
            if (result.Grids.Count != 1)
                return;

            target = result.Grids.First().Owner;
        }

        ApplyRoofs(target, file.RoofTiles);
    }

    /// <summary>
    /// Sets a roof bit on the grid for every roof marker spot, giving the grid roof data if it had none.
    /// </summary>
    public void ApplyRoofs(EntityUid gridUid, List<Vector2> spots)
    {
        if (spots.Count == 0 || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var roof = EnsureComp<RoofComponent>(gridUid);
        foreach (var spot in spots)
        {
            var tile = new Vector2i((int) MathF.Floor(spot.X), (int) MathF.Floor(spot.Y));
            _roof.SetRoof((gridUid, grid, roof), tile, true);
        }
    }
}
