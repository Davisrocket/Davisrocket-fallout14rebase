// #Cythisiax Added - Loads a fresh random town each time the train is sent to one, never the same twice a round.
using System.Linq;
using System.Numerics;
using Content.Shared._ft14.Train;
using Content.Shared.GameTicking;
using Content.Shared.Mind.Components; // #Cythisiax Added - player bodies left in an old town
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Train;

/// <summary>
/// Looks after the random towns, the branch line off Wendover. Nothing is loaded at round start.
/// Every time an admin sends the train to a random town, one of the towns that hasn't been used yet
/// this round gets loaded, and the town before it is retired. A retired town's stop stops working
/// straight away, and once no train is on it or heading to it, anyone still there is brought back to
/// the Wendover platform and the old town is thrown away.
/// </summary>
public sealed partial class RandomTownSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SideMapSystem _sideMaps = default!;
    [Dependency] private SharedTransformSystem _xform = default!;

    private static readonly ProtoId<SideMapPrototype> SideMapId = "RandomTown";
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Towns already used this round.
    /// </summary>
    private readonly HashSet<ResPath> _used = new();

    /// <summary>
    /// Old towns waiting for the train to leave before they get thrown away.
    /// </summary>
    private readonly List<EntityUid> _retiring = new();

    private EntityUid? _current;
    private TimeSpan _nextCheck;

    // #Cythisiax Added - the next town, read in the background ahead of time so loading it never stalls the server
    /// <summary>
    /// A town that's already loaded and waiting to be used next. Its stops are switched off until then.
    /// </summary>
    private EntityUid? _ready;

    /// <summary>
    /// True while the next town is still being read on a side thread.
    /// </summary>
    private bool _preparing;

    /// <summary>
    /// The real route of each stop in the waiting town, put back when the town comes into use.
    /// </summary>
    private readonly Dictionary<EntityUid, string> _parkedRoutes = new();

    /// <summary>
    /// Route name given to stops that aren't in use, so the train never sees them.
    /// </summary>
    private const string OffRoute = "RandomTownOff";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<TrainWaypointComponent, ComponentStartup>(OnWaypointStartup); // #Cythisiax Added
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _used.Clear();
        _retiring.Clear();
        _current = null;
        _ready = null; // #Cythisiax Added
        _preparing = false;
        _parkedRoutes.Clear();
    }

    /// <summary>
    /// How many towns are left to pick from this round.
    /// </summary>
    public int TownsLeft()
    {
        if (!_proto.TryIndex(SideMapId, out var side))
            return 0;

        // #Cythisiax Edited - a town waiting in the wings still counts as one left
        // and so does one still being read in
        var ready = _ready is { } town && !TerminatingOrDeleted(town) || _preparing ? 1 : 0;
        return side.PickFrom.Count(p => !_used.Contains(p)) + ready;
    }

    // #Cythisiax Added - reads the next town on a side thread, called when a countdown to a random town starts
    /// <summary>
    /// Starts getting the next town ready in the background, if one isn't already ready or on its way.
    /// </summary>
    public void PrepareNext()
    {
        if (_preparing || _ready is { } ready && !TerminatingOrDeleted(ready))
            return;

        if (!_proto.TryIndex(SideMapId, out var side))
            return;

        var left = side.PickFrom.Where(p => !_used.Contains(p)).ToList();
        if (left.Count == 0)
            return;

        var path = _random.Pick(left);
        _used.Add(path);
        _preparing = true;

        if (!_sideMaps.LoadOnDemandInBackground(side, path, ground => OnPrepared(ground, path)))
        {
            _preparing = false;
            _used.Remove(path);
        }
    }

    // #Cythisiax Added - most of a background loaded town gets placed bit by bit after it's ready, stops included,
    // so any stop that shows up on the waiting town later gets switched off too
    private void OnWaypointStartup(Entity<TrainWaypointComponent> ent, ref ComponentStartup args)
    {
        if (_ready is not { } town || Transform(ent).MapUid != town || _parkedRoutes.ContainsKey(ent))
            return;

        _parkedRoutes[ent] = ent.Comp.Route;
        ent.Comp.Route = OffRoute;
    }

    private void OnPrepared(EntityUid? ground, ResPath path)
    {
        _preparing = false;
        if (ground is not { } town || TerminatingOrDeleted(town))
        {
            Log.Error($"Random town {path} would not load in the background");
            return;
        }

        // Switch its stops off until it's actually used, so the train doesn't head there early.
        var markers = AllEntityQuery<TrainWaypointComponent, TransformComponent>();
        while (markers.MoveNext(out var uid, out var waypoint, out var xform))
        {
            if (xform.MapUid != town)
                continue;

            _parkedRoutes[uid] = waypoint.Route;
            waypoint.Route = OffRoute;
        }

        _ready = town;
        Log.Info($"Random town {path} is read in and waiting");
    }

    /// <summary>
    /// Puts the waiting town into use, if there is one. Returns its ground map.
    /// </summary>
    private EntityUid? UseReady()
    {
        if (_ready is not { } town || TerminatingOrDeleted(town))
        {
            _ready = null;
            return null;
        }

        _ready = null;
        foreach (var (uid, route) in _parkedRoutes)
        {
            if (TryComp<TrainWaypointComponent>(uid, out var waypoint))
                waypoint.Route = route;
        }

        _parkedRoutes.Clear();

        if (_current is { } old && !TerminatingOrDeleted(old))
            Retire(old);

        _current = town;
        return town;
    }

    /// <summary>
    /// Loads a town that hasn't been used this round and retires the one before it.
    /// False if every town is used up or none would load.
    /// </summary>
    public bool LoadNext(Entity<TrainComponent> train)
    {
        // #Cythisiax Edited - uses the town read ahead of time if there is one, so there's no stall
        if (UseReady() != null)
            return true;

        return LoadTown(ToPrettyString(train.Owner)) != null;
    }

    // #Cythisiax Added - vertibirds flying north off Wendover end up in a random town
    /// <summary>
    /// The town a vertibird flying north should come out over. The one that's out now, or a fresh one if none is.
    /// Null if every town is used up.
    /// </summary>
    public EntityUid? TownForFlight()
    {
        if (_current is { } town && !TerminatingOrDeleted(town))
            return town;

        return UseReady() ?? LoadTown("a vertibird"); // #Cythisiax Edited
    }

    /// <summary>
    /// Whether a vertibird flying north has a town to go to, without loading one.
    /// </summary>
    public bool HasTownForFlight()
    {
        return _current is { } town && !TerminatingOrDeleted(town) || TownsLeft() > 0;
    }

    /// <summary>
    /// Loads a town that hasn't been used this round and retires the one before it. Returns the new town's ground.
    /// </summary>
    private EntityUid? LoadTown(string forWho)
    {
        if (!_proto.TryIndex(SideMapId, out var side))
            return null;

        var left = side.PickFrom.Where(p => !_used.Contains(p)).ToList();
        while (left.Count > 0)
        {
            var path = _random.PickAndTake(left);
            _used.Add(path);

            if (_sideMaps.LoadOnDemand(side, path) is not { } ground)
                continue;

            if (_current is { } old && !TerminatingOrDeleted(old))
                Retire(old);

            _current = ground;
            Log.Info($"Random town {path} loaded for {forWho}, {left.Count} left this round");
            return ground;
        }

        return null;
    }

    /// <summary>
    /// Turns off the old town's stop so the train never goes back, and queues the map to be thrown away.
    /// </summary>
    // #Cythisiax Fixed - the stops are moved off the route instead of ripped out, so a train still parked there
    // keeps knowing where it is and pulls out cleanly
    private void Retire(EntityUid town)
    {
        var markers = AllEntityQuery<TrainWaypointComponent, TransformComponent>();
        while (markers.MoveNext(out _, out var waypoint, out var xform))
        {
            if (xform.MapUid == town)
                waypoint.Route = OffRoute;
        }

        _retiring.Add(town);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_retiring.Count == 0)
            return;

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckEvery;

        for (var i = _retiring.Count - 1; i >= 0; i--)
        {
            var town = _retiring[i];
            if (TerminatingOrDeleted(town))
            {
                _retiring.RemoveAt(i);
                continue;
            }

            if (TrainOnOrHeadingTo(town))
                continue;

            // #Cythisiax Added - the town's sky goes with it, and a vertibird still flying about there gets to leave first
            var levels = TownLevels(town);
            if (VertibirdOn(levels) || VertibirdHeadingTo(levels)) // #Cythisiax Fixed - also waits for one mid hop
                continue;

            // #Cythisiax Fixed - with nowhere to send people home to, hang on to the town rather than delete them with it
            if (FindHomePlatform() == null)
                continue;

            foreach (var level in levels)
            {
                BringEveryoneHome(level);
            }

            _retiring.RemoveAt(i);
            Log.Info($"Random town {ToPrettyString(town)} is done with, throwing it away");
            _sideMaps.Unload(town); // #Cythisiax Edited - takes its level network with it
        }
    }

    // #Cythisiax Added - a town is its ground plus the sky stacked on it
    /// <summary>
    /// The town's ground and every level stacked on it, like its sky.
    /// </summary>
    private List<EntityUid> TownLevels(EntityUid town)
    {
        var levels = new List<EntityUid> { town };
        var query = AllEntityQuery<SideMapComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Ground == town && uid != town && !TerminatingOrDeleted(uid))
                levels.Add(uid);
        }

        return levels;
    }

    private bool VertibirdOn(List<EntityUid> levels)
    {
        var query = AllEntityQuery<Content.Shared._ft14.Vertibird.VertibirdComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            if (xform.MapUid is { } map && levels.Contains(map))
                return true;
        }

        return false;
    }

    // #Cythisiax Added - a vertibird blacked out mid hop toward the town isn't on it yet, but is about to be
    private bool VertibirdHeadingTo(List<EntityUid> levels)
    {
        var sky = EntityManager.System<SideMapSkySystem>();
        foreach (var level in levels)
        {
            if (sky.HasFlightTo(level))
                return true;
        }

        return false;
    }

    private bool TrainOnOrHeadingTo(EntityUid town)
    {
        var trains = AllEntityQuery<TrainComponent, TransformComponent>();
        while (trains.MoveNext(out _, out var train, out var xform))
        {
            if (xform.MapUid == town)
                return true;

            if (train.JumpTarget is { } target && !TerminatingOrDeleted(target) && Transform(target).MapUid == town)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Anyone still in the old town, alive, dead or a ghost, gets put on the Wendover platform beside the
    /// station so nobody is lost when the map goes. If they're in a locker or such, the whole thing comes along.
    /// </summary>
    private void BringEveryoneHome(EntityUid town)
    {
        if (FindHomePlatform() is not { } home)
            return;

        var movers = new HashSet<EntityUid>();
        var actors = AllEntityQuery<TransformComponent>();
        while (actors.MoveNext(out var uid, out var xform))
        {
            if (xform.MapUid != town)
                continue;

            // #Cythisiax Edited - players, and the bodies of players who ghosted out, so they can still be brought back
            if (!HasComp<ActorComponent>(uid) && !(TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind))
                continue;

            // Walk up to whatever is sitting straight on the ground, a locker or a vehicle they're in.
            var top = uid;
            var topXform = xform;
            while (topXform.ParentUid.IsValid() && topXform.ParentUid != town && topXform.GridUid != topXform.ParentUid)
            {
                top = topXform.ParentUid;
                topXform = Transform(top);
            }

            movers.Add(top);
        }

        foreach (var uid in movers)
        {
            _xform.SetCoordinates(uid, home);
            _xform.AttachToGridOrMap(uid);
        }
    }

    /// <summary>
    /// A spot on the Wendover platform, two tiles north of the station marker so it's off the track.
    /// </summary>
    private EntityCoordinates? FindHomePlatform()
    {
        var query = AllEntityQuery<TrainWaypointComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var waypoint, out var xform))
        {
            if (!waypoint.HoldOnReturn || xform.MapUid is not { } map)
                continue;

            return new EntityCoordinates(map, _xform.GetWorldPosition(xform) + new Vector2(0f, 2f));
        }

        return null;
    }
}
