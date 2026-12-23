// #Cythisiax Added - Joins Wendover's sky to the skies of the side maps around it.
// #Cythisiax Edited - four directions now, with a long flight over the open wastes in between
using System.Linq;
using System.Numerics;
using Content.Server._ft14.Vertibird; // #Cythisiax Edited - the vertibird lives in _ft14.Vertibird on this port
using Content.Shared._ft14.Train;
using Content.Shared._ft14.Vertibird; // #Cythisiax Edited - as above
using Content.Shared._ft14.Warps;
using Content.Shared._ft14.ZLevels.Core.Components; // #Cythisiax Edited - re-pointed from the old _MultiZ port to the CMU z-level port (_ft14.ZLevels)
using Content.Shared.GameTicking;
using Content.Server.GameTicking; // #Cythisiax Added - to learn which game map loaded
using Content.Shared._ft14.WastelandMap; // #Cythisiax Added - the territory map's exact edges
using Content.Shared.Popups;
using Robust.Shared.Map; // #Cythisiax Added
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Train;

/// <summary>
/// Lets a flying vertibird travel between Wendover's sky and the side maps around it.
/// The Glowing Sea sits west, the War Zone east, Mohave Valley south and a random town north.
///
/// Fly off the edge of Wendover's ground that way and you come out over the open wastes, a map of empty
/// wasteland. Keep flying the same way for a minute or so and you come out over the side map's near edge.
/// The wastes map is smaller than the flight, so whenever you reach its edge you get wrapped round to the
/// far side, like a treadmill. Turn round out there and you end up back where you started.
/// Fly back out of a side map on the side facing Wendover and it works the same way in reverse.
///
/// Every hop gives the people on board a short black out, the same as the warps and the train.
/// If the open wastes map isn't loaded, the hop goes straight to the far side like it used to.
/// </summary>
public sealed partial class SideMapSkySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SideMapSystem _sideMaps = default!;
    [Dependency] private VertibirdSystem _vertibird = default!;
    [Dependency] private RandomTownSystem _randomTown = default!;
    [Dependency] private SharedPopupSystem _popup = default!; // #Cythisiax Added - tells riders when a trip is called off

    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(0.25);

    /// <summary>
    /// How long the screens stay black before the vertibird pops over.
    /// </summary>
    private static readonly TimeSpan BlackoutTime = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// A much shorter black out for wrapping round the open wastes, just enough to hide the jump.
    /// </summary>
    private static readonly TimeSpan WrapBlackoutTime = TimeSpan.FromSeconds(0.4);

    /// <summary>
    /// How far out past the edge of the ground the vertibird comes out on the other side.
    /// Well short of the cross distance so it can't bounce straight back.
    /// </summary>
    private const float ArriveMargin = 12f;

    /// <summary>
    /// How many tiles over the open wastes a trip takes. A vertibird tops out at 12 tiles a second,
    /// so this is a bit over a minute flat out.
    /// </summary>
    private const float FlightDistance = 900f;

    /// <summary>
    /// How far back the way they came someone has to fly over the open wastes before it counts as turning round.
    /// </summary>
    private const float TurnBackDistance = 200f;

    /// <summary>
    /// How far in from the edge of the open wastes the wrap kicks in, and where it puts you on the far side.
    /// Kept clear of the wall round the edge.
    /// </summary>
    private const float WrapInset = 20f;

    private static readonly ProtoId<SideMapPrototype> WastesId = "FlightWastes";
    private static readonly ProtoId<SideMapPrototype> RandomTownId = "RandomTown";

    private TimeSpan _nextCheck;

    /// <summary>
    /// Vertibirds whose riders are blacked out, waiting to pop over.
    /// </summary>
    private readonly Dictionary<EntityUid, PendingHop> _pending = new();

    /// <summary>
    /// Vertibirds out over the open wastes, and where they're off to.
    /// </summary>
    private readonly Dictionary<EntityUid, Flight> _flights = new();

    /// <summary>
    /// Where the ground of each map starts and ends, worked out once. The grids never move.
    /// </summary>
    private readonly Dictionary<EntityUid, Box2> _groundBounds = new();

    private readonly List<EntityUid> _done = new();

    // #Cythisiax Added - crafts whose hop could not finish and need sending back
    private readonly List<EntityUid> _recover = new();

    // #Cythisiax Added - scratch list for clearing out old entries
    private readonly List<EntityUid> _stale = new();

    /// <summary>
    /// Where a hop lands. Either a set spot, or just past one edge of a map's ground with the vertibird
    /// keeping its place along that edge as far as the map goes.
    /// </summary>
    private record struct PendingHop(
        EntityUid SkyMap,
        EntityUid GroundMap,
        SideMapSide? ArriveEdge,
        Vector2? Spot,
        LocId? Region,
        TimeSpan At);

    /// <summary>
    /// One end of a trip over the open wastes. Either the game map, or a side map by its prototype.
    /// </summary>
    private record struct TripEnd(EntityUid MainMap, ProtoId<SideMapPrototype>? Side);

    private sealed class Flight
    {
        public SideMapSide Heading;
        public TripEnd From;
        public TripEnd To;
        public float Travelled;
        public Vector2 LastPosition;

        // #Cythisiax Added - already on the way back after something went wrong, so it only gets one go
        public bool Recovering;
    }

    // #Cythisiax Added - which game map each map is, so its edges can come from the territory map settings
    private readonly Dictionary<MapId, string> _gameMapByMapId = new();

    // #Cythisiax Added - after a trip gets called off the craft waits a bit before it can start another,
    // so riders don't get the travel screen over and over if something keeps going wrong
    private readonly Dictionary<EntityUid, TimeSpan> _retryAfter = new();
    private static readonly TimeSpan CancelCooldown = TimeSpan.FromSeconds(20);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<PostGameMapLoad>(OnPostGameMapLoad); // #Cythisiax Added
    }

    private void OnPostGameMapLoad(PostGameMapLoad ev)
    {
        _gameMapByMapId[ev.Map] = ev.GameMap.ID;
        _groundBounds.Clear();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _pending.Clear();
        _flights.Clear();
        _groundBounds.Clear();
        _gameMapByMapId.Clear(); // #Cythisiax Added
        _retryAfter.Clear(); // #Cythisiax Added
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        FinishHops(now);

        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckEvery;

        var wastes = FindWastes();
        PruneStale(); // #Cythisiax Added - forget deleted vertibirds and maps

        var query = EntityQueryEnumerator<VertibirdComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var vertibird, out var xform))
        {
            if (_pending.ContainsKey(uid) || xform.MapUid is not { } map)
                continue;

            // #Cythisiax Edited - Left the open wastes sky some other way, like an admin teleport. Forget the trip.
            // While it isn't cruising out there the trip is on hold, so the spot is kept up to date and nothing stale gets counted later.
            if (_flights.TryGetValue(uid, out var held))
            {
                if (wastes is not { } w || map != w.Sky)
                    EndFlight(uid);
                else if (vertibird.State != VertibirdFlightState.Cruising)
                    held.LastPosition = _xform.GetWorldPosition(xform);
            }

            if (vertibird.State != VertibirdFlightState.Cruising)
                continue;

            // #Cythisiax Added - a trip was just called off, give it a moment before trying again
            if (_retryAfter.TryGetValue(uid, out var retryAt))
            {
                if (now < retryAt)
                    continue;
                _retryAfter.Remove(uid);
            }

            var position = _xform.GetWorldPosition(xform);
            PendingHop? hop;
            if (wastes is { } open && map == open.Sky)
                hop = FlyOverWastes(uid, vertibird, open, position);
            else
                hop = FindDeparture(uid, map, position, wastes);

            if (hop is not { } next)
                continue;

            StartHop(uid, map, next, now);
        }
    }

    private void StartHop(EntityUid uid, EntityUid map, PendingHop hop, TimeSpan now)
    {
        // Wake the far side now so it's ready by the time they land there.
        _sideMaps.Wake(hop.SkyMap);
        _sideMaps.Wake(hop.GroundMap);

        var wrap = hop.Spot != null && hop.SkyMap == map;
        var blackoutTime = wrap ? WrapBlackoutTime : BlackoutTime;
        _pending[uid] = hop with { At = now + blackoutTime };

        var blackout = new AutoWarperTravelEvent((float) (blackoutTime + TimeSpan.FromSeconds(0.25)).TotalSeconds);
        foreach (var session in GetRiders(uid, map))
        {
            RaiseNetworkEvent(blackout, session.Channel);
        }
    }

    /// <summary>
    /// A vertibird over Wendover or a side map. Works out whether it has flown far enough off the edge to leave,
    /// and if so starts its trip over the open wastes, or straight to the far side if there are no open wastes.
    /// </summary>
    private PendingHop? FindDeparture(EntityUid uid, EntityUid map, Vector2 position, (EntityUid Ground, EntityUid Sky)? wastes)
    {
        foreach (var main in MainMaps())
        {
            if (TopSky(main) is not { } mainSky)
                continue;

            // Leaving the game map's sky. Every way that has a side map waiting counts.
            if (map == mainSky && GetGroundBounds(main) is { } mainBounds)
            {
                foreach (var proto in _proto.EnumeratePrototypes<SideMapPrototype>())
                {
                    if (proto.Side == SideMapSide.None || !OffEdge(position, mainBounds, proto.Side, proto.SkyCrossDistance))
                        continue;

                    if (!SideIsReachable(proto, main))
                        continue;

                    var from = new TripEnd(main, null);
                    var to = new TripEnd(main, proto.ID);
                    return StartTrip(uid, position, proto.Side, from, to, wastes);
                }
            }

            // Leaving a side map's sky on the side facing home.
            var sides = AllEntityQuery<SideMapComponent>();
            while (sides.MoveNext(out var ground, out var comp))
            {
                if (comp.Ground != ground || comp.MainMap != main || comp.Sky != map
                    || !_proto.TryIndex<SideMapPrototype>(comp.Prototype, out var proto) || proto.Side == SideMapSide.None
                    || GetGroundBounds(ground) is not { } sideBounds)
                    continue;

                var home = Opposite(proto.Side);
                if (!OffEdge(position, sideBounds, home, proto.SkyCrossDistance))
                    continue;

                var from = new TripEnd(main, proto.ID);
                var to = new TripEnd(main, null);
                return StartTrip(uid, position, home, from, to, wastes);
            }
        }

        return null;
    }

    /// <summary>
    /// Puts the vertibird out over the open wastes heading the right way, or straight to the far side if
    /// the open wastes aren't loaded.
    /// </summary>
    private PendingHop? StartTrip(EntityUid uid, Vector2 position, SideMapSide heading, TripEnd from, TripEnd to,
        (EntityUid Ground, EntityUid Sky)? wastes)
    {
        if (wastes is not { } open || GetGroundBounds(open.Ground) is not { } bounds)
            return Arrive(to, heading);

        // Come in over the edge we're flying away from, keeping the same place along that edge as near as fits.
        var inner = bounds.Enlarged(-WrapInset);
        var spot = heading switch
        {
            SideMapSide.West => new Vector2(inner.Right, Math.Clamp(position.Y, inner.Bottom, inner.Top)),
            SideMapSide.East => new Vector2(inner.Left, Math.Clamp(position.Y, inner.Bottom, inner.Top)),
            SideMapSide.North => new Vector2(Math.Clamp(position.X, inner.Left, inner.Right), inner.Bottom),
            _ => new Vector2(Math.Clamp(position.X, inner.Left, inner.Right), inner.Top),
        };

        _flights[uid] = new Flight
        {
            Heading = heading,
            From = from,
            To = to,
            Travelled = 0f,
            LastPosition = spot,
        };

        return new PendingHop(open.Sky, open.Ground, null, spot, null, TimeSpan.Zero); // #Cythisiax Edited - the pilot overlay says where they are now, no welcome banner
    }

    /// <summary>
    /// A vertibird out over the open wastes. Counts how far it's flown the way it's heading, wraps it round
    /// at the edges, and sends it on once it's flown far enough. Flying back far enough turns the trip round.
    /// </summary>
    private PendingHop? FlyOverWastes(EntityUid uid, VertibirdComponent vertibird, (EntityUid Ground, EntityUid Sky) wastes, Vector2 position)
    {
        // #Cythisiax Edited - the shared helper makes the fallback trip
        if (GetOrMakeFlight(uid, position) is not { } flight)
            return null;

        flight.Travelled += Vector2.Dot(position - flight.LastPosition, Step(flight.Heading));
        flight.LastPosition = position;

        // Flown far enough back the way they came. Turn the trip round, they've still got the distance to cover.
        if (flight.Travelled <= -TurnBackDistance)
        {
            (flight.From, flight.To) = (flight.To, flight.From);
            flight.Heading = Opposite(flight.Heading);
            flight.Travelled = FlightDistance - TurnBackDistance;
        }

        if (flight.Travelled >= FlightDistance)
        {
            // #Cythisiax Edited - the trip stays on the books until the hop lands, so a failed arrival can still send them back
            var arrival = Arrive(flight.To, flight.Heading);
            if (arrival != null)
                return arrival;

            // #Cythisiax Added - nowhere to arrive, so take them back the way they came instead of leaving them stuck
            return RecoverFromWastes(uid, flight, "vertibird-flight-stranded");
        }

        SendInfo(vertibird, flight);

        // Off the edge of the open wastes. Wrap round to the far side, same speed and heading.
        if (GetGroundBounds(wastes.Ground) is not { } bounds)
            return null;

        var inner = bounds.Enlarged(-WrapInset);
        var shift = Vector2.Zero;
        if (position.X < inner.Left)
            shift.X = inner.Width;
        else if (position.X > inner.Right)
            shift.X = -inner.Width;
        if (position.Y < inner.Bottom)
            shift.Y = inner.Height;
        else if (position.Y > inner.Top)
            shift.Y = -inner.Height;

        if (shift == Vector2.Zero)
            return null;

        return new PendingHop(wastes.Sky, wastes.Ground, null, shift, null, TimeSpan.Zero);
    }

    /// <summary>
    /// Where a trip comes out, just past the near edge of the place it was heading for.
    /// Null if that place isn't there any more, in which case they come out back home instead.
    /// </summary>
    private PendingHop? Arrive(TripEnd to, SideMapSide heading)
    {
        var edge = Opposite(heading);

        if (to.Side is not { } sideId)
        {
            if (TopSky(to.MainMap) is not { } mainSky)
                return null;

            var returnRegion = FindReturnRegion(heading);
            return new PendingHop(mainSky, to.MainMap, edge, null, returnRegion, TimeSpan.Zero);
        }

        if (!_proto.TryIndex(sideId, out var proto))
            return null;

        // The random town loads one now if none is out, and it can't be thrown away while a vertibird is there.
        var ground = sideId == RandomTownId ? _randomTown.TownForFlight() : FindLoadedSide(sideId);
        if (ground is not { } sideGround || !TryComp<SideMapComponent>(sideGround, out var comp) || comp.Sky is not { } sky)
        {
            // Nowhere to go that way after all. Bring them back over home instead.
            return TopSky(to.MainMap) is { } homeSky
                ? new PendingHop(homeSky, to.MainMap, heading, null, FindReturnRegion(heading), TimeSpan.Zero)
                : null;
        }

        return new PendingHop(sky, sideGround, edge, null, proto.Region, TimeSpan.Zero);
    }

    private void FinishHops(TimeSpan now)
    {
        if (_pending.Count == 0)
            return;

        _done.Clear();
        _recover.Clear();
        foreach (var (uid, hop) in _pending)
        {
            if (now < hop.At)
                continue;

            _done.Add(uid);

            // It landed, changed level or got wrecked during the black out. Call it off.
            if (TerminatingOrDeleted(uid)
                || !TryComp<VertibirdComponent>(uid, out var vertibird)
                || vertibird.State != VertibirdFlightState.Cruising)
            {
                EndFlight(uid);
                continue;
            }

            // #Cythisiax Added - the place it was headed for got deleted or never had edges, tell the riders and send it back
            if (TerminatingOrDeleted(hop.SkyMap))
            {
                Log.Warning($"Trip for {ToPrettyString(uid)} called off, the sky map {hop.SkyMap} was deleted"); // #Cythisiax Added - say why in the log
                _recover.Add(uid);
                continue;
            }

            var position = _xform.GetWorldPosition(uid);
            Vector2 target;
            if (hop.ArriveEdge is { } edge)
            {
                if (GetGroundBounds(hop.GroundMap) is not { } bounds)
                {
                    Log.Warning($"Trip for {ToPrettyString(uid)} called off, no bounds for ground map {ToPrettyString(hop.GroundMap)}"); // #Cythisiax Added - say why in the log
                    _recover.Add(uid); // #Cythisiax Edited - used to just vanish and leave the craft stuck
                    continue;
                }

                target = edge switch
                {
                    SideMapSide.West => new Vector2(bounds.Left - ArriveMargin, Math.Clamp(position.Y, bounds.Bottom, bounds.Top)),
                    SideMapSide.East => new Vector2(bounds.Right + ArriveMargin, Math.Clamp(position.Y, bounds.Bottom, bounds.Top)),
                    SideMapSide.North => new Vector2(Math.Clamp(position.X, bounds.Left, bounds.Right), bounds.Top + ArriveMargin),
                    _ => new Vector2(Math.Clamp(position.X, bounds.Left, bounds.Right), bounds.Bottom - ArriveMargin),
                };
            }
            else if (hop.Spot is { } spot)
            {
                // A wrap round the open wastes moves it by this much. A trip start puts it on this spot.
                var wrap = Transform(uid).MapUid == hop.SkyMap;
                if (wrap && _flights.TryGetValue(uid, out var flight))
                {
                    // #Cythisiax Fixed - it kept flying during the black out, so count that distance before the jump
                    flight.Travelled += Vector2.Dot(position - flight.LastPosition, Step(flight.Heading));
                    target = position + spot;
                    flight.LastPosition = target;
                }
                else
                {
                    target = wrap ? position + spot : spot;
                }
            }
            else
            {
                _recover.Add(uid);
                continue;
            }

            _sideMaps.Wake(hop.SkyMap);
            _vertibird.MoveToSkyMap(uid, vertibird, hop.SkyMap, target);

            if (hop.Region is { } region)
            {
                var arrival = new AutoWarperArrivalEvent(Loc.GetString(region));
                foreach (var session in GetRiders(uid, hop.SkyMap))
                {
                    RaiseNetworkEvent(arrival, session.Channel);
                }
            }
        }

        foreach (var uid in _done)
        {
            _pending.Remove(uid);
        }

        // Done after the pending list is tidied so a new hop for the same craft isn't wiped.
        foreach (var uid in _recover)
        {
            CancelTrip(uid, now);
        }
    }

    // #Cythisiax Added - a hop could not finish. Tell the riders and, out over the wastes, send the craft back where it came from.
    private void CancelTrip(EntityUid uid, TimeSpan now)
    {
        if (TerminatingOrDeleted(uid) || Transform(uid).MapUid is not { } map)
            return;

        if (FindWastes() is { } open && map == open.Sky
            && _flights.TryGetValue(uid, out var flight) && !flight.Recovering
            && RecoveryHop(flight) is { } back)
        {
            flight.Recovering = true;
            TellRiders(uid, map, "vertibird-flight-cancelled-home", PopupType.LargeCaution);
            StartHop(uid, map, back, now);
            return;
        }

        TellRiders(uid, map, "vertibird-flight-cancelled", PopupType.LargeCaution);
        EndFlight(uid);
        _retryAfter[uid] = now + CancelCooldown; // #Cythisiax Added
    }

    /// <summary>
    /// Where a trip goes back to if it can't carry on. The place it left from, or home if that is gone too.
    /// </summary>
    private PendingHop? RecoveryHop(Flight flight)
    {
        var back = Arrive(flight.From, Opposite(flight.Heading));
        if (back != null)
            return back;

        var main = flight.From.MainMap;
        if (!main.IsValid() || TerminatingOrDeleted(main))
            main = MainMaps().FirstOrDefault();

        return main.IsValid() ? Arrive(new TripEnd(main, null), Opposite(flight.Heading)) : null;
    }

    private PendingHop? RecoverFromWastes(EntityUid uid, Flight flight, string message)
    {
        if (flight.Recovering || RecoveryHop(flight) is not { } back)
        {
            // Nothing left to go back to either. Drop the trip, the craft carries on like an admin dropped it there.
            EndFlight(uid);
            return null;
        }

        flight.Recovering = true;
        if (Transform(uid).MapUid is { } map)
            TellRiders(uid, map, message, PopupType.LargeCaution);

        return back;
    }

    /// <summary>
    /// True when this map is the sky or ground of the open wastes. A vertibird must never land there.
    /// </summary>
    public bool IsOverWastes(EntityUid? map)
    {
        return map is { } m && FindWastes() is { } open && (m == open.Sky || m == open.Ground);
    }

    /// <summary>
    /// For the vertibird's automatic descent. A craft that has lost its pilot or fuel over the open wastes
    /// must not come down on empty ground, so this sends it back the way it came instead.
    /// True means the craft is out there and being dealt with, so don't land it now.
    /// </summary>
    public bool KeepOffWastes(EntityUid uid, VertibirdComponent vertibird)
    {
        if (vertibird.State != VertibirdFlightState.Cruising
            || FindWastes() is not { } open || Transform(uid).MapUid is not { } map || map != open.Sky)
            return false;

        if (_pending.ContainsKey(uid))
            return true;

        var flight = GetOrMakeFlight(uid, _xform.GetWorldPosition(uid));
        if (flight == null)
            return false;

        var hop = RecoverFromWastes(uid, flight, "vertibird-flight-sent-home");
        if (hop is not { } next)
            return false;

        StartHop(uid, map, next, _timing.CurTime);
        return true;
    }

    /// <summary>
    /// Whether any vertibird is on its way to this map, counting its ground and sky levels, either with a hop
    /// waiting to land or a trip over the open wastes that ends or turns round there. Used so a random town
    /// isn't packed away under a flight.
    /// </summary>
    public bool HasFlightTo(EntityUid map)
    {
        TryComp<SideMapComponent>(map, out var comp);

        foreach (var hop in _pending.Values)
        {
            if (SameSide(hop.SkyMap, map, comp) || SameSide(hop.GroundMap, map, comp))
                return true;
        }

        // #Cythisiax Fixed - a flight north always lands at whichever town is out now, never an old one
        // being packed away, so trips over the wastes only count for the fixed side maps
        if (comp == null || comp.Prototype == RandomTownId)
            return false;

        foreach (var flight in _flights.Values)
        {
            if (flight.To.Side is { } toId && toId.Id == comp.Prototype || flight.From.Side is { } fromId && fromId.Id == comp.Prototype)
                return true;
        }

        return false;
    }

    private bool SameSide(EntityUid candidate, EntityUid map, SideMapComponent? comp)
    {
        if (candidate == map)
            return true;

        return comp != null && TryComp<SideMapComponent>(candidate, out var other) && other.Ground == comp.Ground;
    }

    private Flight? GetOrMakeFlight(EntityUid uid, Vector2 position)
    {
        if (_flights.TryGetValue(uid, out var flight))
            return flight;

        // Got out here without a trip, like an admin teleport. Fly any way and you end up home.
        var main = MainMaps().FirstOrDefault();
        if (!main.IsValid())
            return null;

        flight = new Flight
        {
            Heading = SideMapSide.North,
            From = new TripEnd(main, null),
            To = new TripEnd(main, null),
            LastPosition = position,
        };
        _flights[uid] = flight;
        return flight;
    }

    /// <summary>
    /// Drops a trip and puts the pilot's overlay away.
    /// </summary>
    private void EndFlight(EntityUid uid)
    {
        if (!_flights.Remove(uid))
            return;

        if (!TerminatingOrDeleted(uid) && TryComp<VertibirdComponent>(uid, out var vertibird))
            SendToPilot(vertibird, new VertibirdFlightInfoEvent { Active = false });
    }

    /// <summary>
    /// Sends the pilot, and only the pilot, how the trip is going. Called on every check while cruising over the wastes.
    /// </summary>
    private void SendInfo(VertibirdComponent vertibird, Flight flight)
    {
        var place = flight.To.Side is { } id && _proto.TryIndex(id, out var proto) && proto.Region is { } region
            ? Loc.GetString(region)
            : Loc.GetString("train-region-wendover");

        SendToPilot(vertibird, new VertibirdFlightInfoEvent
        {
            Active = true,
            Destination = place,
            Heading = flight.Heading,
            Flown = Math.Max(0f, flight.Travelled),
            Left = Math.Max(0f, FlightDistance - flight.Travelled),
            Total = FlightDistance,
            TurnBackIn = TurnBackDistance + flight.Travelled,
        });
    }

    private void SendToPilot(VertibirdComponent vertibird, VertibirdFlightInfoEvent info)
    {
        if (vertibird.Pilot is not { } pilot || !TryComp<ActorComponent>(pilot, out var actor))
            return;

        RaiseNetworkEvent(info, actor.PlayerSession.Channel);
    }

    private void TellRiders(EntityUid uid, EntityUid map, string message, PopupType type)
    {
        var text = Loc.GetString(message);
        foreach (var session in GetRiders(uid, map))
        {
            _popup.PopupEntity(text, uid, session, type);
        }
    }

    /// <summary>
    /// Forgets trips of deleted vertibirds and cached ground sizes of deleted maps.
    /// </summary>
    private void PruneStale()
    {
        _stale.Clear();
        foreach (var uid in _flights.Keys)
        {
            if (TerminatingOrDeleted(uid))
                _stale.Add(uid);
        }

        foreach (var uid in _stale)
        {
            _flights.Remove(uid);
        }

        _stale.Clear();
        foreach (var map in _groundBounds.Keys)
        {
            if (TerminatingOrDeleted(map))
                _stale.Add(map);
        }

        foreach (var map in _stale)
        {
            _groundBounds.Remove(map);
        }

        _stale.Clear();
    }

    /// <summary>
    /// The open wastes ground and its sky, if they're loaded.
    /// </summary>
    private (EntityUid Ground, EntityUid Sky)? FindWastes()
    {
        if (FindLoadedSide(WastesId) is not { } ground
            || !TryComp<SideMapComponent>(ground, out var comp) || comp.Sky is not { } sky || TerminatingOrDeleted(sky))
            return null;

        return (ground, sky);
    }

    private EntityUid? FindLoadedSide(ProtoId<SideMapPrototype> id)
    {
        var sides = AllEntityQuery<SideMapComponent>();
        while (sides.MoveNext(out var ground, out var comp))
        {
            if (comp.Ground == ground && comp.Prototype == id && !TerminatingOrDeleted(ground))
                return ground;
        }

        return null;
    }

    /// <summary>
    /// Whether a side map is there to fly to from this game map. The random town counts as long as a town
    /// is out or there's one left to load.
    /// </summary>
    private bool SideIsReachable(SideMapPrototype proto, EntityUid main)
    {
        if (proto.ID == RandomTownId)
            return _randomTown.HasTownForFlight();

        var sides = AllEntityQuery<SideMapComponent>();
        while (sides.MoveNext(out var ground, out var comp))
        {
            if (comp.Ground == ground && comp.Prototype == proto.ID && comp.MainMap == main && comp.Sky != null)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The place name for coming home, from whichever side map sits the way they came from.
    /// </summary>
    private LocId? FindReturnRegion(SideMapSide heading)
    {
        var from = Opposite(heading);
        foreach (var proto in _proto.EnumeratePrototypes<SideMapPrototype>())
        {
            if (proto.Side == from && proto.ReturnRegion is { } region)
                return region;
        }

        return null;
    }

    /// <summary>
    /// Every game map that has side maps hanging off it.
    /// </summary>
    private HashSet<EntityUid> MainMaps()
    {
        var mains = new HashSet<EntityUid>();
        var sides = AllEntityQuery<SideMapComponent>();
        while (sides.MoveNext(out _, out var comp))
        {
            if (comp.MainMap.IsValid() && !TerminatingOrDeleted(comp.MainMap))
                mains.Add(comp.MainMap);
        }

        return mains;
    }

    /// <summary>
    /// The real open sky over a game map, climbing past any upper floors of buildings on the way up.
    /// </summary>
    private EntityUid? TopSky(EntityUid ground)
    {
        if (!TryComp<CMUZLevelMapComponent>(ground, out var z) || z.MapAbove is not { } above)
            return null;

        for (var i = 0; i < 8 && HasComp<CMUZLevelInteriorComponent>(above); i++)
        {
            if (!TryComp<CMUZLevelMapComponent>(above, out var upZ) || upZ.MapAbove is not { } higher)
                break;

            above = higher;
        }

        return above;
    }

    private static bool OffEdge(Vector2 position, Box2 bounds, SideMapSide side, float distance)
    {
        return side switch
        {
            SideMapSide.West => position.X < bounds.Left - distance,
            SideMapSide.East => position.X > bounds.Right + distance,
            SideMapSide.North => position.Y > bounds.Top + distance,
            SideMapSide.South => position.Y < bounds.Bottom - distance,
            _ => false,
        };
    }

    private static Vector2 Step(SideMapSide side)
    {
        return side switch
        {
            SideMapSide.West => new Vector2(-1f, 0f),
            SideMapSide.East => new Vector2(1f, 0f),
            SideMapSide.North => new Vector2(0f, 1f),
            SideMapSide.South => new Vector2(0f, -1f),
            _ => Vector2.Zero,
        };
    }

    private static SideMapSide Opposite(SideMapSide side)
    {
        return side switch
        {
            SideMapSide.West => SideMapSide.East,
            SideMapSide.East => SideMapSide.West,
            SideMapSide.North => SideMapSide.South,
            SideMapSide.South => SideMapSide.North,
            _ => SideMapSide.None,
        };
    }

    /// <summary>
    /// The edges of the biggest grid on a map, which is the playable ground. Worked out once per map.
    /// </summary>
    private Box2? GetGroundBounds(EntityUid map)
    {
        if (_groundBounds.TryGetValue(map, out var cached))
            return cached;

        // #Cythisiax Added - a game map uses the territory map's edges, which match the real playable area tile
        // for tile. The grid's own box can be wrong or cover trimmed off land, and then a vertibird in the middle of
        // Wendover counted as flying off the edge and kept getting the travel screen
        if (TryComp<MapComponent>(map, out var mapComp)
            && _gameMapByMapId.TryGetValue(mapComp.MapId, out var gameMapId)
            && _proto.TryIndex<WastelandMapConfigPrototype>(gameMapId, out var config)
            && config.WorldBounds != default)
        {
            _groundBounds[map] = config.WorldBounds;
            return config.WorldBounds;
        }

        Box2? best = null;
        var bestArea = 0f;
        var grids = AllEntityQuery<MapGridComponent, TransformComponent>();
        while (grids.MoveNext(out var uid, out var grid, out var xform))
        {
            if (xform.MapUid != map)
                continue;

            var box = _xform.GetWorldMatrix(uid).TransformBox(grid.LocalAABB);
            var area = box.Width * box.Height;
            if (area <= bestArea)
                continue;

            bestArea = area;
            best = box;
        }

        if (best is { } found)
            _groundBounds[map] = found;

        return best;
    }

    /// <summary>
    /// Every player inside the vertibird, at any depth, so seats, cargo and passengers all count.
    /// </summary>
    private List<ICommonSession> GetRiders(EntityUid vertibird, EntityUid map)
    {
        var list = new List<ICommonSession>();
        var query = EntityQueryEnumerator<ActorComponent, TransformComponent>();
        while (query.MoveNext(out _, out var actor, out var xform))
        {
            if (xform.MapUid != map)
                continue;

            var parent = xform.ParentUid;
            for (var i = 0; i < 8 && parent.IsValid() && parent != map; i++)
            {
                if (parent == vertibird)
                {
                    list.Add(actor.PlayerSession);
                    break;
                }

                parent = Transform(parent).ParentUid;
            }
        }

        return list;
    }
}
