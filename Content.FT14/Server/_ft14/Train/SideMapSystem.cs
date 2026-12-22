// #Cythisiax Added - Loads side maps at round start and pauses them while nobody is there.
using Content.Server._ft14.ZLevels.Core; // #Cythisiax Edited - re-pointed from the old _MultiZ port to the CMU z-level port (_ft14.ZLevels)
using Content.Server._ft14.Maps; // #Cythisiax Added
using Content.Server.GameTicking;
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Train;
using Robust.Shared.Configuration;
using Content.Shared._ft14.ZLevels.Core.Components; // #Cythisiax Added - spotting upper building floors
using Content.Shared.GameTicking;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Train;

/// <summary>
/// Loads the side maps listed in sideMap prototypes when their game map loads, each on its own map.
/// They are NOT added to the station, so the station's biggest grid, shuttles, round end docking and
/// event spawns all stay on the main map. A side map can have sky maps stacked on it, the same way
/// Wendover has its sky, so vertibirds flying over it see the ground below.
///
/// Every couple of seconds it checks each side map. If no player is on it or in its sky, no train is on it
/// and no train is jumping to it, and the grace time has run out, the ground and its skies get paused together.
/// The moment a player shows up by any means, or a train heads its way, they all get woken back up.
/// </summary>
public sealed partial class SideMapSystem : EntitySystem // #Cythisiax Edited - partial for the background loader
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private CMUZLevelsSystem _multiZ = default!; // #Cythisiax Edited - non-(RA0051) while re-pointing to the CMU z-levels
    [Dependency] private IConfigurationManager _cfg = default!; // side maps off unless game.side_maps_enabled
    [Dependency] private IRobustRandom _random = default!; // #Cythisiax Added - for PickFrom

    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(2);
    private TimeSpan _nextCheck;

    private readonly HashSet<EntityUid> _busyMaps = new();
    private readonly HashSet<EntityUid> _busyGroups = new(); // #Cythisiax Edited - grouped by ground map, so two random towns never keep each other awake
    private readonly Dictionary<string, EntityUid> _mainMaps = new(); // #Cythisiax Added - game map id to its map

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PostGameMapLoad>(OnPostGameMapLoad);
        // The player specific version of this event may be taken by the z-level PVS code, and the engine allows only one,
        // so listen to the general one and filter down to players that changed maps.
        SubscribeLocalEvent<EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        // #Cythisiax Edited - also throws away any half loaded background side maps
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _mainMaps.Clear();
            ClearBackground();
        });
    }

    private void OnPostGameMapLoad(PostGameMapLoad ev)
    {
        var mainMap = _map.GetMap(ev.Map);
        _mainMaps[ev.GameMap.ID] = mainMap; // #Cythisiax Added - remembered for side maps loaded later on

        // Off by default: a round runs only the game map and its own levels
        if (!_cfg.GetCVar(SideMapCVars.SideMapsEnabled))
            return;

        foreach (var side in _proto.EnumeratePrototypes<SideMapPrototype>())
        {
            if (!side.GameMaps.Contains(ev.GameMap.ID))
                continue;

            // #Cythisiax Added - on demand side maps, like the random towns, load later when asked for
            if (side.OnDemand)
                continue;

            // #Cythisiax Edited - a side map with a PickFrom list loads one of them at random each round
            var path = side.PickFrom.Count > 0 ? _random.Pick(side.PickFrom) : side.Path;

            // #Cythisiax Added - huge maps read on a side thread so round start doesn't freeze
            if (side.LoadInBackground)
            {
                StartBackgroundLoad(side, path, mainMap, ev.GameMap.ID);
                continue;
            }

            LoadSide(side, path, mainMap, ev.GameMap.ID);
        }
    }

    // #Cythisiax Added - lets on demand side maps load in the middle of a round
    /// <summary>
    /// Loads one map of an on demand side map now, next to whichever of its game maps is running.
    /// Gives back the ground map, or null if no game map for it is loaded or the file would not load.
    /// </summary>
    public EntityUid? LoadOnDemand(SideMapPrototype side, ResPath path)
    {
        if (!_cfg.GetCVar(SideMapCVars.SideMapsEnabled))
            return null;

        foreach (var gameMap in side.GameMaps)
        {
            if (_mainMaps.TryGetValue(gameMap, out var mainMap) && !TerminatingOrDeleted(mainMap))
                return LoadSide(side, path, mainMap, gameMap);
        }

        return null;
    }

    // #Cythisiax Added - random towns are big, so they can be read in the background ahead of time
    /// <summary>
    /// Starts reading one map of an on demand side map on a side thread. Once it's put together, done gets
    /// the ground map, or null if it failed. False if no game map for it is running.
    /// </summary>
    public bool LoadOnDemandInBackground(SideMapPrototype side, ResPath path, Action<EntityUid?> done)
    {
        if (!_cfg.GetCVar(SideMapCVars.SideMapsEnabled))
            return false;

        foreach (var gameMap in side.GameMaps)
        {
            if (_mainMaps.TryGetValue(gameMap, out var mainMap) && !TerminatingOrDeleted(mainMap))
            {
                StartBackgroundLoad(side, path, mainMap, gameMap, done);
                return true;
            }
        }

        return false;
    }

    // #Cythisiax Added - throws away a side map loaded mid round and every level stacked with it
    /// <summary>
    /// Deletes a side map's ground and all its levels, and lets go of its level network.
    /// </summary>
    public void Unload(EntityUid ground)
    {
        var levels = new List<EntityUid>();
        var query = AllEntityQuery<SideMapComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Ground == ground)
                levels.Add(uid);
        }

        if (TryComp<SideMapComponent>(ground, out var groundComp) && groundComp.Network is { } network)
            _multiZ.RemoveSideMapNetwork(network, levels);

        foreach (var level in levels)
        {
            QueueDel(level);
        }
    }

    // #Cythisiax Edited - prepared holds files a side thread already read, null loads them the normal way
    private EntityUid? LoadSide(SideMapPrototype side, ResPath path, EntityUid mainMap, string gameMapId,
        Dictionary<ResPath, PreparedMapFile>? prepared = null)
    {
        if (!TryLoadSideFile(path, side.ID, prepared, out var map))
        {
            Log.Error($"Could not load side map {side.ID} from {path}");
            return null;
        }

        var ground = map.Value.Owner;
        _map.InitializeMap(map.Value.Comp.MapId);
        var groundComp = AddSideMap(ground, side, mainMap, ground);
        Log.Info($"Loaded side map {side.ID} from {path} for {gameMapId} as map {map.Value.Comp.MapId}");

        // Skies stacked on top, lowest first.
        var depths = new Dictionary<EntityUid, int> { [ground] = 0 };
        var depth = 1;
        foreach (var skyPath in side.MapsAbove)
        {
            if (!TryLoadSideFile(skyPath, side.ID, prepared, out var sky)) // #Cythisiax Edited
            {
                Log.Error($"Could not load sky map {skyPath} for side map {side.ID}");
                continue;
            }

            _map.InitializeMap(sky.Value.Comp.MapId);
            AddSideMap(sky.Value.Owner, side, mainMap, ground);
            _multiZ.FollowDay(sky.Value.Owner, ground); // #Cythisiax Added - the sky was pitch black
            // #Cythisiax Edited - upper building floors aren't the sky, so vertibirds cross over from the real one
            if (!HasComp<CMUZLevelInteriorComponent>(sky.Value.Owner))
                groundComp.Sky ??= sky.Value.Owner;
            depths[sky.Value.Owner] = depth++;
        }

        // #Cythisiax Added - and the levels underneath, top first
        depth = -1;
        foreach (var belowPath in side.MapsBelow)
        {
            if (!TryLoadSideFile(belowPath, side.ID, prepared, out var below)) // #Cythisiax Edited
            {
                Log.Error($"Could not load the map under side map {side.ID} from {belowPath}");
                continue;
            }

            _map.InitializeMap(below.Value.Comp.MapId);
            AddSideMap(below.Value.Owner, side, mainMap, ground);
            depths[below.Value.Owner] = depth--;
        }

        // #Cythisiax Edited - the ground remembers its network so it can be thrown away with the map
        if (depths.Count > 1)
        {
            if (_multiZ.TryCreateSideMapNetwork(side.ID, depths, out var network))
                groundComp.Network = network;
            else
                Log.Warning($"Levels are switched off, so side map {side.ID} has no sky to fly over");
        }

        return ground;
    }

    private SideMapComponent AddSideMap(EntityUid map, SideMapPrototype side, EntityUid mainMap, EntityUid ground)
    {
        var comp = EnsureComp<SideMapComponent>(map);
        comp.Prototype = side.ID;
        comp.PauseWhenEmpty = side.PauseWhenEmpty;
        comp.Grace = side.Grace;
        comp.LastBusy = _timing.CurTime;
        comp.MainMap = mainMap;
        comp.Ground = ground;
        return comp;
    }

    /// <summary>
    /// Wakes a side map up right now, along with its ground and skies, and resets their grace time.
    /// Does nothing for maps that are not side maps.
    /// </summary>
    public void Wake(EntityUid? mapUid)
    {
        if (mapUid is not { } uid || !TryComp<SideMapComponent>(uid, out var side))
            return;

        var now = _timing.CurTime;
        var query = AllEntityQuery<SideMapComponent>();
        while (query.MoveNext(out var other, out var otherSide))
        {
            if (otherSide.Ground != side.Ground) // #Cythisiax Edited - only this map's own levels
                continue;

            otherSide.LastBusy = now;
            if (_map.IsPaused(other))
                _map.SetPaused(other, false);
        }
    }

    /// <summary>
    /// Same as the other Wake, for callers that only have a map id.
    /// </summary>
    public void Wake(MapId mapId)
    {
        if (_map.TryGetMap(mapId, out var mapUid))
            Wake(mapUid);
    }

    public bool IsSideMap(MapId mapId)
    {
        return _map.TryGetMap(mapId, out var mapUid) && HasComp<SideMapComponent>(mapUid);
    }

    private void OnParentChanged(ref EntParentChangedMessage args)
    {
        // Only care about something hopping onto a different map, and only if it is a player.
        if (args.Transform.MapUid is not { } newMap || newMap == args.OldMapId)
            return;

        if (!HasComp<SideMapComponent>(newMap) || !HasComp<ActorComponent>(args.Entity))
            return;

        Wake(newMap);
    }

    private void OnPlayerAttached(PlayerAttachedEvent ev)
    {
        Wake(Transform(ev.Entity).MapUid);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateBackground(); // #Cythisiax Added - every tick, placing is spread out by time

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckEvery;

        // Work out which maps have someone on them, once per check.
        _busyMaps.Clear();
        var actors = AllEntityQuery<ActorComponent, TransformComponent>();
        while (actors.MoveNext(out _, out _, out var xform))
        {
            if (xform.MapUid is { } mapUid)
                _busyMaps.Add(mapUid);
        }

        var trains = AllEntityQuery<TrainComponent, TransformComponent>();
        while (trains.MoveNext(out _, out var train, out var xform))
        {
            if (xform.MapUid is { } mapUid)
                _busyMaps.Add(mapUid);

            if (train.JumpTarget is { } target && !TerminatingOrDeleted(target) && Transform(target).MapUid is { } targetMap)
                _busyMaps.Add(targetMap);
        }

        // A ground map and its skies count as busy together, so someone flying over keeps the ground below awake.
        _busyGroups.Clear();
        var sides = AllEntityQuery<SideMapComponent, MapComponent>();
        while (sides.MoveNext(out var uid, out var side, out _))
        {
            if (_busyMaps.Contains(uid))
                _busyGroups.Add(side.Ground);
        }

        sides = AllEntityQuery<SideMapComponent, MapComponent>();
        while (sides.MoveNext(out var uid, out var side, out _))
        {
            if (_busyGroups.Contains(side.Ground))
            {
                side.LastBusy = now;
                if (_map.IsPaused(uid))
                    _map.SetPaused(uid, false);
                continue;
            }

            if (!side.PauseWhenEmpty || _map.IsPaused(uid) || now - side.LastBusy < side.Grace)
                continue;

            _map.SetPaused(uid, true);
        }
    }
}
