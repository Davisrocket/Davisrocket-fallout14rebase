// #Cythisiax Added - Wendover train. Loads the train car and drives it between route markers.
using System.Linq;
using System.Numerics;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Systems;
using Content.Server.GameTicking;
using Content.Server.RoundEnd;
using Content.Shared._ft14.Warps;
using Content.Shared.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Gibbing; // #Cythisiax Edited - Wizden gibbing replaces the fork's BodySystem.GibBody
using Content.Shared.GameTicking;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Shuttles.Components;
using Content.Server.Chat.Managers; // #Cythisiax Added - departure countdown
using Content.Shared.Chat; // #Cythisiax Added
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility; // #Cythisiax Added - escaping announcement text
using Content.Shared._ft14.Train;
using Content.Shared.Item; // #Cythisiax Added - loose items left on the ride
using Content.Shared.Mind.Components; // #Cythisiax Added - player bodies left on the ride

namespace Content.Server._ft14.Train;

/// <summary>
/// What happened when something asked a train to go to the end of round station.
/// </summary>
public enum TrainRoundEndResult
{
    /// <summary>The blackout started and the train is on its way.</summary>
    Sent,
    /// <summary>The train was mid jump, it will head off as soon as it lands.</summary>
    Queued,
    /// <summary>The train is already parked at the end of round station.</summary>
    AlreadyThere,
    /// <summary>No end of round station marker is loaded for this route.</summary>
    NoStation,
}

/// <summary>
/// What happened when an admin sent the train somewhere.
/// </summary>
public enum TrainTripResult
{
    /// <summary>The train is on its way.</summary>
    Sent,
    /// <summary>It's already parked there, or already on its way there.</summary>
    AlreadyThere,
    /// <summary>It's halfway through a jump. Try again in a moment.</summary>
    Busy,
    /// <summary>That place has no train station loaded.</summary>
    NoDestination,
    /// <summary>Every random town has already been used this round.</summary>
    NoTownsLeft, // #Cythisiax Added
    /// <summary>The train is standing still, so it leaves after the one minute countdown.</summary>
    Countdown, // #Cythisiax Added
}

/// <summary>
/// Runs the trains.
/// The train car is its own little grid. We make it kinematic so it slides over the map without
/// bumping into the ground or walls, then each tick we point its speed at the next marker.
/// Players who step on board get carried along by the normal grid walking code, nothing special needed.
///
/// The world runs west to east. The Glowing Sea, then Wendover, then the War Zone.
/// The train always works its way marker by marker toward one stop, going east or west as needed.
/// Admins run it. Nothing happens until an admin loads the train from the Staff tab or with starttrain.
/// It loads in the west tunnel and rolls east to the Wendover station, where it parks.
/// From then on an admin picks a place on the Staff tab train panel, the War Zone, Wendover or the Glowing Sea,
/// and the train heads there and parks until it's sent somewhere else.
/// Going between places it rides the long train ride map first, and it never stops at a jump.
/// When the round end countdown gets close, a train parked at Wendover leaves so it reaches the east tunnel
/// right as the round ends. When the round end screen shows, any train pops east to the War Zone and parks there.
/// Anyone standing in front of the moving train gets gibbed.
/// The far maps are side maps that nap while empty, see SideMapSystem. The train wakes them before it jumps.
/// </summary>
public sealed partial class TrainSystem : EntitySystem // #Cythisiax Edited - partial for the horn, fares and ride events
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private SideMapSystem _sideMaps = default!;
    [Dependency] private ChatSystem _chat = default!; // #Cythisiax Added - approach warning
    [Dependency] private RandomTownSystem _randomTown = default!; // #Cythisiax Added
    [Dependency] private IChatManager _chatManager = default!; // #Cythisiax Added - departure countdown

    /// <summary>
    /// How long after the screens start going black the train pops over. Short, so the train never sits still,
    /// it keeps rolling right up to the jump and carries on at the same speed on the other side.
    /// </summary>
    private static readonly TimeSpan BlackoutTime = TimeSpan.FromSeconds(0.3);

    /// <summary>
    /// How long the riders' screens stay black in all.
    /// </summary>
    private static readonly TimeSpan FadeTime = TimeSpan.FromSeconds(0.8);

    /// <summary>
    /// Place name shown when the train pulls onto the train ride map.
    /// </summary>
    private static readonly LocId RideRegion = "train-region-ride";

    // #Cythisiax Added - played with the approach warning
    private static readonly SoundSpecifier ApproachSound = new SoundPathSpecifier("/Audio/Items/airhorn.ogg");

    /// <summary>
    /// Extra seconds the train gives itself when timing the trip to the tunnel before the round ends.
    /// </summary>
    private static readonly TimeSpan LaunchSlack = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How often a parked or launching train looks at the round end countdown.
    /// </summary>
    private static readonly TimeSpan LaunchCheckEvery = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How far ahead of the train's nose the kill strip reaches, in tiles.
    /// </summary>
    private const float FrontReach = 0.6f;

    private readonly HashSet<EntityUid> _hitMobs = new();

    // #Cythisiax Added - the home station's map, worked out once per tick instead of every time it's asked
    private readonly Dictionary<string, MapId?> _homeMapCache = new();

    public override void Initialize()
    {
        base.Initialize();
        // The train no longer loads on its own at round start. Admins load it.
        SubscribeLocalEvent<RoundEndMessageEvent>(OnRoundEnded);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        _homeMapCache.Clear(); // #Cythisiax Added

        var trains = EntityQueryEnumerator<TrainComponent, PhysicsComponent>();
        while (trains.MoveNext(out var uid, out var train, out var body))
        {
            Step((uid, train, body), now, frameTime);
            UpdateMovingSound(uid, train); // #Cythisiax Added
        }
    }

    // #Cythisiax Added - how long the train waits after the button is pressed, and when it calls out the time left
    private static readonly TimeSpan CountdownTime = TimeSpan.FromMinutes(1);
    private static readonly int[] CountdownCalls = { 30, 10 };

    // #Cythisiax Added - plays the wheels on the track while the train is rolling and stops them once it halts
    /// <summary>
    /// Starts the rolling sound when the train gets going and stops it when it stands still.
    /// The sound sits on the train itself, so it follows it everywhere, map hops included.
    /// </summary>
    private void UpdateMovingSound(EntityUid uid, TrainComponent train)
    {
        var moving = train.CurrentSpeed > 0.5f && !train.Finished;
        var playing = train.MovingStream is { } stream && !TerminatingOrDeleted(stream);

        if (moving && !playing && train.MovingSound != null && _timing.CurTime >= train.NextMovingSoundTry)
        {
            var audio = train.MovingSound.Params.WithLoop(true);
            train.MovingStream = _audio.PlayPvs(train.MovingSound, uid, audio)?.Entity;
            // #Cythisiax Fixed - if it didn't start, wait a second before trying again
            if (train.MovingStream == null)
                train.NextMovingSoundTry = _timing.CurTime + TimeSpan.FromSeconds(1);
        }
        else if (!moving && playing)
        {
            train.MovingStream = _audio.Stop(train.MovingStream);
        }
    }

    // #Cythisiax Added - countdown messages only go to people on the same map as the train
    /// <summary>
    /// Sends a Wendover Rail message to everyone on the train's map, with the horn if asked.
    /// </summary>
    private void AnnounceOnTrainMap(EntityUid trainUid, string message, bool horn)
    {
        var filter = Filter.BroadcastMap(Transform(trainUid).MapID);
        var sender = Loc.GetString("train-announcement-sender");
        var wrapped = Loc.GetString("chat-manager-sender-announcement-wrap-message",
            ("sender", sender), ("message", FormattedMessage.EscapeText(message)));

        _chatManager.ChatMessageToManyFiltered(filter, ChatChannel.Radio, message, wrapped, trainUid, false, true, Color.Gold);

        if (horn)
            _audio.PlayGlobal(ApproachSound, filter, true, AudioParams.Default.WithVolume(-2f));
    }

    // #Cythisiax Added - counts the train down then sends it off
    /// <summary>
    /// Calls out the time left and sends the train on its way once the minute is up.
    /// Returns true while the countdown is still going, so the train stays put.
    /// </summary>
    private bool TickCountdown(Entity<TrainComponent> train, TimeSpan now)
    {
        if (train.Comp.CountdownEnds is not { } ends || train.Comp.CountdownPlace is not { } place)
        {
            ClearCountdown(train.Comp);
            return false;
        }

        var left = (int) Math.Ceiling((ends - now).TotalSeconds);
        foreach (var call in CountdownCalls)
        {
            if (left > call || train.Comp.CountdownLastCall <= call)
                continue;

            train.Comp.CountdownLastCall = call;
            AnnounceOnTrainMap(train, Loc.GetString("train-depart-countdown", ("seconds", call)), false);
            break;
        }

        if (now < ends)
            return true;

        ClearCountdown(train.Comp);

        var result = SendTo(train, place, false);
        if (result is TrainTripResult.Sent)
        {
            // Wendover already gets its own leaving message naming the stop, so only the other maps need this one.
            if (FindHome(GetRoute(train.Comp.Route)) is not { } home || Transform(home.Owner).MapID != Transform(train).MapID)
                AnnounceOnTrainMap(train, Loc.GetString("train-departing-now"), true);
        }
        else
        {
            AnnounceOnTrainMap(train, Loc.GetString("train-depart-cancelled"), false);
        }

        return false;
    }

    // #Cythisiax Added - one place that wipes the countdown
    private static void ClearCountdown(TrainComponent train)
    {
        train.CountdownEnds = null;
        train.CountdownPlace = null;
    }

    /// <summary>
    /// True if this spawner already has a live train out.
    /// </summary>
    public bool HasTrain(TrainSpawnerComponent spawner)
    {
        return spawner.Train is { } old && !TerminatingOrDeleted(old);
    }

    /// <summary>
    /// Loads the train car on top of the spawner marker and gets it going. Returns the train, or null if loading failed.
    /// If the spawner already has a train out, that one is returned instead.
    /// </summary>
    public EntityUid? SpawnTrain(Entity<TrainSpawnerComponent, TrainWaypointComponent> spawner)
    {
        if (HasTrain(spawner.Comp1))
            return spawner.Comp1.Train;

        var xform = Transform(spawner);
        var origin = TrainOrigin(_xform.GetWorldPosition(xform), spawner.Comp1.AnchorTile);

        if (!_loader.TryLoadGrid(xform.MapID, spawner.Comp1.GridPath, out var grid, offset: origin))
        {
            Log.Error($"Could not load the train car {spawner.Comp1.GridPath} for {ToPrettyString(spawner.Owner)}");
            return null;
        }

        var uid = grid.Value.Owner;
        MakeKinematic(uid);

        var train = EnsureComp<TrainComponent>(uid);
        train.Route = spawner.Comp2.Route;
        train.Speed = spawner.Comp1.Speed;
        train.Acceleration = spawner.Comp1.Acceleration;
        train.BrakeDistance = spawner.Comp1.BrakeDistance;
        train.MinSpeed = spawner.Comp1.MinSpeed;
        train.AnchorTile = spawner.Comp1.AnchorTile;
        train.DepartSound = spawner.Comp1.DepartSound;
        train.MovingSound = spawner.Comp1.MovingSound; // #Cythisiax Added
        train.UseRide = spawner.Comp1.RideBetweenRegions;
        EnsureComp<TrainRideEventsComponent>(uid); // #Cythisiax Added - things can happen out on the ride
        train.Target = spawner.Owner;
        train.LastMarker = spawner.Owner;
        train.Destination = FindHome(GetRoute(train.Route))?.Owner ?? spawner.Owner;
        train.DwellUntil = _timing.CurTime + spawner.Comp2.Dwell;

        spawner.Comp1.Train = uid;
        WarnIfApproachingHome(xform.MapUid); // #Cythisiax Added
        Log.Info($"Train {ToPrettyString(uid)} loaded at {ToPrettyString(spawner.Owner)} on route {train.Route}");
        return uid;
    }

    /// <summary>
    /// Sends the train to one of its stops, where it parks until it's sent somewhere else.
    /// Works from anywhere, even parked for good at the War Zone after the round. It drives off whichever
    /// way gets it there. Out on the train ride it turns round if it was riding away from the new place.
    /// </summary>
    public TrainTripResult SendTo(Entity<TrainComponent> train, TrainPlace place, bool countdown = true) // #Cythisiax Edited - countdown
    {
        if (train.Comp.JumpTarget != null)
            return TrainTripResult.Busy;

        // #Cythisiax Added - a standing train gives everyone a minute's warning before it pulls out
        if (countdown && train.Comp.CurrentSpeed <= 0f)
        {
            // Already counting down. Just change where it's going, the clock keeps running.
            if (train.Comp.CountdownEnds != null)
            {
                train.Comp.CountdownPlace = place;
                return TrainTripResult.Countdown;
            }

            if (CheckCanSend(train.Comp, place) is { } problem)
                return problem;

            // #Cythisiax Added - start reading the next town now so it's ready when the minute is up
            if (place == TrainPlace.RandomTown)
                _randomTown.PrepareNext();

            train.Comp.CountdownPlace = place;
            train.Comp.CountdownEnds = _timing.CurTime + CountdownTime;
            train.Comp.CountdownLastCall = (int) CountdownTime.TotalSeconds;
            AnnounceOnTrainMap(train, Loc.GetString("train-depart-countdown", ("seconds", (int) CountdownTime.TotalSeconds)), true);
            return TrainTripResult.Countdown;
        }

        // #Cythisiax Added - every trip to a random town goes to a new one that hasn't been used this round
        if (place == TrainPlace.RandomTown)
        {
            if (PlaceOf(train.Comp.Destination) == TrainPlace.RandomTown && !train.Comp.Holding && !train.Comp.Finished)
                return TrainTripResult.AlreadyThere;

            if (!_randomTown.LoadNext(train))
                return TrainTripResult.NoTownsLeft;
        }

        var route = GetRoute(train.Comp.Route);
        if (FindPlace(route, place) is not { } stop)
        {
            // #Cythisiax Added - a town that loaded with no station marker is a broken town file, say so
            if (place == TrainPlace.RandomTown)
                Log.Error($"Train {ToPrettyString(train.Owner)} loaded a random town but it has no station marker");
            return TrainTripResult.NoDestination;
        }

        if (train.Comp.Destination == stop.Owner && !train.Comp.Launching)
            return TrainTripResult.AlreadyThere;

        // Wipe whatever it was doing, including being done for good at the end of round station.
        var wasParked = train.Comp.Holding || train.Comp.Finished;
        train.Comp.Finished = false;
        train.Comp.Holding = false;
        train.Comp.Launching = false;
        train.Comp.RoundEndPending = false;
        train.Comp.RoundEndTrip = false;
        train.Comp.Destination = stop.Owner;

        // Out on the train ride. If it's riding away from the new place, turn round and ride back the way it came.
        if (train.Comp.Target is { } rideEnd && HasComp<TrainRideEndComponent>(rideEnd))
        {
            if (train.Comp.AfterRide is { } ahead && train.Comp.LastMarker is { } behind
                && RouteDistance(route, ahead, stop.Owner) > RouteDistance(route, behind, stop.Owner)
                && OtherRideEnd(rideEnd) is { } backEnd)
            {
                train.Comp.Target = backEnd;
                train.Comp.AfterRide = behind;
                train.Comp.LastMarker = ahead;
                train.Comp.CurrentSpeed = 0f;
            }

            return TrainTripResult.Sent;
        }

        // Somewhere off the route entirely. Pop straight over to the new place.
        var trainMap = Transform(train).MapID;
        if (!route.Any(w => Transform(w.Owner).MapID == trainMap))
        {
            train.Comp.DwellUntil = null;
            StartJump(train, stop.Owner, stop.Comp.Region, false);
            return TrainTripResult.Sent;
        }

        // On the route. If it's parked, pull away now. If it's rolling, it finishes this stretch and then turns.
        if (train.Comp.Target is not { } target || TerminatingOrDeleted(target))
        {
            train.Comp.Target = stop.Owner;
            train.Comp.DwellUntil = null;
        }
        else if (wasParked || train.Comp.DwellUntil != null)
        {
            train.Comp.DwellUntil = _timing.CurTime;
        }

        return TrainTripResult.Sent;
    }

    // #Cythisiax Added - catches the obvious no goes before a countdown starts, so nobody waits a minute for nothing
    /// <summary>
    /// The reason the train can't go to this place right now, or null if it can.
    /// The real send at the end of the countdown checks again.
    /// </summary>
    private TrainTripResult? CheckCanSend(TrainComponent train, TrainPlace place)
    {
        if (place == TrainPlace.RandomTown)
        {
            if (PlaceOf(train.Destination) == TrainPlace.RandomTown && !train.Holding && !train.Finished)
                return TrainTripResult.AlreadyThere;

            return _randomTown.TownsLeft() > 0 ? null : TrainTripResult.NoTownsLeft;
        }

        if (FindPlace(GetRoute(train.Route), place) is not { } stop)
            return TrainTripResult.NoDestination;

        if (train.Destination == stop.Owner && !train.Launching)
            return TrainTripResult.AlreadyThere;

        return null;
    }

    /// <summary>
    /// The station marker for one of the places, if that map is loaded.
    /// Wendover is the home station, the Glowing Sea is the trip stop and the War Zone is the end of round station.
    /// The random town and any later stops say which place they are on the marker itself.
    /// </summary>
    public Entity<TrainWaypointComponent>? FindPlace(List<Entity<TrainWaypointComponent>> route, TrainPlace place)
    {
        foreach (var marker in route)
        {
            if (PlaceOf(marker.Owner) == place)
                return marker;
        }

        return null;
    }

    /// <summary>
    /// Which of the places this marker is the station for, if any.
    /// </summary>
    public TrainPlace? PlaceOf(EntityUid? marker)
    {
        if (marker is not { } uid || !TryComp<TrainWaypointComponent>(uid, out var waypoint))
            return null;

        // #Cythisiax Added - newer stops name their place straight out
        if (waypoint.Place is { } place)
            return place;

        if (HasComp<TrainRoundEndDestinationComponent>(uid))
            return TrainPlace.WarZone;
        if (waypoint.HoldOnReturn)
            return TrainPlace.Wendover;
        if (waypoint.Trip)
            return TrainPlace.GlowingSea;
        return null;
    }

    /// <summary>
    /// Where the train is parked, where it's heading, and a plain line about what it's up to, for the admin panel.
    /// </summary>
    public (TrainPlace? ParkedAt, TrainPlace? HeadingTo, string Status) Describe(TrainComponent train)
    {
        var parked = (train.Holding || train.Finished) && train.Target == train.Destination;
        var at = parked ? PlaceOf(train.Target) : null;
        var to = parked ? null : PlaceOf(train.Destination);

        // #Cythisiax Fixed - during the countdown the panel shows where it's about to go
        if (train.CountdownPlace is { } pending && train.CountdownEnds != null)
            to = pending;

        // #Cythisiax Edited - the status line comes from the locale file now
        var where = to is { } t ? PlaceName(t) : Loc.GetString("train-place-next-stop");
        var status = train.JumpTarget != null ? Loc.GetString("train-status-jumping")
            : train.CountdownEnds is { } ends && train.CountdownPlace is { } next
                ? Loc.GetString("train-status-countdown", ("place", PlaceName(next)), ("seconds", CountdownSecondsLeft(train) ?? 0))
            : parked ? Loc.GetString("train-status-parked", ("place", at is { } a ? PlaceName(a) : Loc.GetString("train-place-a-stop")))
            : train.Launching ? Loc.GetString("train-status-launching")
            : train.RideHalted ? Loc.GetString("train-status-halted", ("place", where))
            : train.AfterRide != null ? Loc.GetString("train-status-ride", ("place", where))
            : train.DwellUntil != null ? Loc.GetString("train-status-waiting", ("place", where))
            : Loc.GetString("train-status-rolling", ("place", where));

        return (at, to, status);
    }

    // #Cythisiax Added - seconds left on the departure countdown, or null with no countdown going
    public int? CountdownSecondsLeft(TrainComponent train)
    {
        if (train.CountdownEnds is not { } ends)
            return null;

        return Math.Max(0, (int) Math.Ceiling((ends - _timing.CurTime).TotalSeconds));
    }

    // #Cythisiax Edited - names come from the locale file
    public static string PlaceName(TrainPlace place)
    {
        // #Cythisiax Fixed - static methods cannot reach the system Loc, use the shared one
        return Robust.Shared.Localization.Loc.GetString("train-place-name", ("place", place.ToString()));
    }

    /// <summary>
    /// How many markers apart two markers are along the route. Big number if either isn't on it.
    /// </summary>
    private static int RouteDistance(List<Entity<TrainWaypointComponent>> route, EntityUid a, EntityUid b)
    {
        var ia = route.FindIndex(w => w.Owner == a);
        var ib = route.FindIndex(w => w.Owner == b);
        return ia < 0 || ib < 0 ? int.MaxValue : Math.Abs(ia - ib);
    }

    /// <summary>
    /// The home station, the stop that parks the train when it comes back. Null if Wendover's station isn't loaded.
    /// </summary>
    // #Cythisiax Fixed - used to fall back to the first marker, which is Mohave, so Wendover rules ran on the wrong map
    private static Entity<TrainWaypointComponent>? FindHome(List<Entity<TrainWaypointComponent>> route)
    {
        var home = route.FirstOrDefault(w => w.Comp.HoldOnReturn);
        return home.Comp != null ? home : null;
    }

    // #Cythisiax Added - the home station's map, cached for the rest of this tick
    private MapId? HomeMap(string route)
    {
        if (_homeMapCache.TryGetValue(route, out var cached))
            return cached;

        MapId? map = FindHome(GetRoute(route)) is { } home ? Transform(home.Owner).MapID : null;
        _homeMapCache[route] = map;
        return map;
    }

    /// <summary>
    /// Sends the train to its end of round station, same as when the round ends.
    /// If the train is in the middle of a jump it gets queued and goes right after it lands.
    /// </summary>
    public TrainRoundEndResult SendToRoundEndStation(Entity<TrainComponent> train)
    {
        // #Cythisiax Added - the round end trip wins over any departure countdown
        ClearCountdown(train.Comp);

        if (train.Comp.Finished)
            return TrainRoundEndResult.AlreadyThere;

        if (train.Comp.JumpTarget != null)
        {
            if (train.Comp.JumpFinishes)
                return TrainRoundEndResult.Sent;

            train.Comp.RoundEndPending = true;
            return TrainRoundEndResult.Queued;
        }

        if (FindRoundEndStation(train.Comp.Route) is not { } station)
        {
            Log.Warning($"Train {ToPrettyString(train.Owner)} has no end of round station on route {train.Comp.Route}");
            return TrainRoundEndResult.NoStation;
        }

        train.Comp.Holding = false;
        train.Comp.Launching = false;
        train.Comp.DwellUntil = null;
        train.Comp.AfterRide = null;

        // No time for the long ride at round end. Pop straight over to the War Zone. If the station is a route
        // marker with track leading in, come out at the start of that track and roll in, otherwise land right on it.
        var stationMap = Transform(station.Owner).MapID;
        train.Comp.RideHalted = false; // #Cythisiax Added - no ride event holds up the round end
        train.Comp.RideSpeedCap = null;
        if (HasComp<TrainWaypointComponent>(station.Owner))
        {
            train.Comp.RoundEndTrip = true;
            train.Comp.Destination = station.Owner;

            if (Transform(train).MapID == stationMap)
            {
                train.Comp.Target = NextTarget(train.Comp) ?? station.Owner;
                return TrainRoundEndResult.Sent;
            }

            var entry = GetRoute(train.Comp.Route)
                .FirstOrDefault(w => Transform(w.Owner).MapID == stationMap);
            if (entry.Comp != null && entry.Owner != station.Owner)
            {
                // #Cythisiax Fixed - a jump that never started doesn't leave the round end trip half set up
                if (!StartJump(train, entry.Owner, entry.Comp.Region ?? station.Comp.Region, false))
                {
                    train.Comp.RoundEndTrip = false;
                    return TrainRoundEndResult.NoStation;
                }

                return TrainRoundEndResult.Sent;
            }
        }

        train.Comp.Destination = station.Owner;
        StartJump(train, station.Owner, station.Comp.Region, true);
        return TrainRoundEndResult.Sent;
    }

    private Entity<TrainRoundEndDestinationComponent>? FindRoundEndStation(string route)
    {
        var query = AllEntityQuery<TrainRoundEndDestinationComponent>();
        while (query.MoveNext(out var uid, out var dest))
        {
            if (dest.Route == route && !TerminatingOrDeleted(uid))
                return (uid, dest);
        }

        return null;
    }

    /// <summary>
    /// Every marker on a route, in order, across every map that is loaded. Ties on order go by entity id
    /// so the order never flips between calls.
    /// </summary>
    public List<Entity<TrainWaypointComponent>> GetRoute(string route)
    {
        var list = new List<Entity<TrainWaypointComponent>>();
        var query = AllEntityQuery<TrainWaypointComponent>();
        while (query.MoveNext(out var uid, out var waypoint))
        {
            if (waypoint.Route == route && !TerminatingOrDeleted(uid))
                list.Add((uid, waypoint));
        }

        return list.OrderBy(w => w.Comp.Order).ThenBy(w => w.Owner).ToList();
    }

    private void OnRoundEnded(RoundEndMessageEvent ev)
    {
        // The round end screen just went up. Every train still running heads off to the end of round station.
        var query = AllEntityQuery<TrainComponent>();
        while (query.MoveNext(out var uid, out var train))
        {
            SendToRoundEndStation((uid, train));
        }
    }

    private void Step(Entity<TrainComponent, PhysicsComponent> ent, TimeSpan now, float frameTime)
    {
        var uid = ent.Owner;
        var train = ent.Comp1;
        var body = ent.Comp2;

        // #Cythisiax Added - stays put while the departure countdown runs, even parked for good at the War Zone
        if (train.CountdownEnds != null && TickCountdown((uid, train), now))
            return;

        if (train.Finished)
            return;

        // Screens are black. Pop over once the blackout has had time to kick in.
        if (train.JumpTarget is { } jumpTarget)
        {
            if (train.JumpAt is { } jumpAt && now < jumpAt)
                return;

            FinishJump(ent, jumpTarget, now);
            return;
        }

        // Parked until an admin sends it somewhere. If it's parked at Wendover, leave when the round end countdown
        // is close enough that the trip to the east tunnel ends right as the round does.
        if (train.Holding)
        {
            // #Cythisiax Fixed - the stop it was parked at went away, like a thrown away town, so stop parking and head home
            if (train.Target is not { } parkedAt || TerminatingOrDeleted(parkedAt))
            {
                Log.Warning($"Train {ToPrettyString(uid)} lost the stop it was parked at, heading home");
                train.Holding = false;
                train.Target = null;
            }
            else
            {
                if (PlaceOf(train.Target) == TrainPlace.Wendover)
                    TryLaunchForRoundEnd(ent, now);

                return;
            }
        }

        // Heading for the tunnel or waiting there, but an admin called the round end off. Go back and park.
        if (train.Launching && now >= train.NextLaunchCheck)
        {
            train.NextLaunchCheck = now + LaunchCheckEvery;
            if (_roundEnd.ExpectedCountdownEnd == null)
                CancelLaunch(train);
        }

        // Parked at a stop. Wait it out, then pick the next marker and toot the horn.
        if (train.DwellUntil is { } until)
        {
            if (now < until)
                return;

            // Sitting at the launch spot waiting for the round end screen. Nothing to do until then.
            if (train.Launching && train.Target == train.Destination)
                return;

            train.DwellUntil = null;

            // Already where it was going, so park here until an admin sends it on.
            if (train.Target is { } here && here == train.Destination)
            {
                Park(train, now);
                return;
            }

            train.Target = NextTarget(train);

            // Only toot when pulling away from a standstill, not when rolling past a marker.
            if (train.CurrentSpeed <= 0f && train.DepartSound != null && train.Target != null)
                _audio.PlayPvs(train.DepartSound, uid);

            // #Cythisiax Added - tells Wendover where the train is off to when it pulls out
            if (train.CurrentSpeed <= 0f && train.Target != null)
                AnnounceLeavingHome(uid, train, PlaceOf(train.Destination));
        }

        // Riding the long stretch between regions. Roll to the far end at speed, then pop out where it was headed.
        if (train.Target is { } rideEnd && !TerminatingOrDeleted(rideEnd) && HasComp<TrainRideEndComponent>(rideEnd))
        {
            // #Cythisiax Added - a ride event stopped the train, brake and wait
            if (train.RideHalted)
            {
                BrakeTowards(ent, rideEnd, frameTime);
                return;
            }

            // #Cythisiax Edited - the ride goes at its own faster speed, or slower while a ride event says so
            // Under a cap it eases down to it at braking pace rather than dropping speed in one go.
            var rideTop = train.RideSpeedCap is { } cap
                ? MathF.Min(train.RideSpeed, MathF.Max(cap, train.CurrentSpeed - train.RideBrake * frameTime))
                : train.RideSpeed;
            if (DriveTo(ent, rideEnd, false, frameTime, rideTop, train.RideAcceleration))
                LeaveRide((uid, train));

            return;
        }

        if (train.Target is not { } target
            || TerminatingOrDeleted(target)
            || !TryComp<TrainWaypointComponent>(target, out var waypoint))
        {
            // The marker went away, maybe its map got unloaded. Head straight for home instead.
            var hadTarget = train.Target != null; // #Cythisiax Added - only complain once, not every tick
            Stop(uid, body);
            train.Target = null;
            if (FindHome(GetRoute(train.Route)) is not { } home)
            {
                if (hadTarget)
                    Log.Error($"Train {ToPrettyString(uid)} lost its way and there is no home station loaded"); // #Cythisiax Added
                return;
            }

            train.Target = home.Owner;
            train.Destination = home.Owner;
            return;
        }

        // Next marker is on another map, or it asks for a jump. Pop over without slowing down.
        if (waypoint.Jump || Transform(target).MapID != Transform(uid).MapID)
        {
            // Going between regions. Ride the long stretch of track first, then pop out where it was headed.
            // #Cythisiax Edited - only on the hop to or from Wendover, so hopping to the Glowing Sea
            // straight from a random town is one ride and not two
            if (train.UseRide && TouchesHome(train, uid, target) && FindRideStart(train, target) is { } rideStart)
            {
                train.AfterRide = target;
                StartJump((uid, train), rideStart, RideRegion, false);
                return;
            }

            StartJump((uid, train), target, waypoint.Region, false);
            return;
        }

        // #Cythisiax Edited - goes slower while it's in Wendover
        if (DriveTo(ent, target, StopsAt(train, target), frameTime, TopSpeedHere(uid, train)))
            Arrive(ent, (target, waypoint), now);
    }

    // #Cythisiax Added - Wendover gets its own slower top speed
    /// <summary>
    /// How fast the train may go where it is right now. Slower on Wendover's map, normal everywhere else.
    /// </summary>
    private float TopSpeedHere(EntityUid trainUid, TrainComponent train)
    {
        if (HomeMap(train.Route) is not { } homeMap) // #Cythisiax Edited - cached once per tick
            return train.Speed;

        return Transform(trainUid).MapID == homeMap
            ? MathF.Min(train.TownSpeed, train.Speed)
            : train.Speed;
    }

    /// <summary>
    /// Moves the train one tick toward a marker. Picks up speed bit by bit after leaving, cruises at the top speed,
    /// and if it's stopping there eases off once it's close so it rolls in gently.
    /// Returns true once it's sitting on the marker. When it isn't stopping there it keeps its speed.
    /// </summary>
    private bool DriveTo(Entity<TrainComponent, PhysicsComponent> ent, EntityUid marker, bool stops, float frameTime,
        float? topSpeed = null, float? acceleration = null) // #Cythisiax Edited - ride speed
    {
        var (uid, train, body) = ent;
        var trainXform = Transform(uid);
        var dest = TrainOrigin(_xform.GetWorldPosition(marker), train.AnchorTile);
        var delta = dest - _xform.GetWorldPosition(trainXform);
        var distance = delta.Length();

        var speed = MathF.Min(train.CurrentSpeed + (acceleration ?? train.Acceleration) * frameTime, topSpeed ?? train.Speed);
        if (stops)
            speed = MathF.Min(speed, BrakingSpeed(train, distance));

        speed = MathF.Max(speed, train.MinSpeed);
        train.CurrentSpeed = speed;

        // Close enough to get there this tick, so snap onto the spot.
        if (distance <= speed * frameTime)
        {
            // #Cythisiax Fixed - the last little slide still counts for anyone on the track
            if (distance > 0.001f)
                RunOver(uid, trainXform, delta / distance, distance);

            _xform.SetWorldPosition(uid, dest);

            // Just rolling past this marker, so it keeps moving. Only a real stop halts it.
            if (stops)
                Stop(uid, body);

            return true;
        }

        var direction = delta / distance;
        _physics.SetLinearVelocity(uid, direction * speed, body: body);
        RunOver(uid, trainXform, direction, speed * frameTime);
        return false;
    }

    // #Cythisiax Added - warns Wendover so nobody's standing on the track when the train rolls in
    /// <summary>
    /// Tells everyone at Wendover a train is on its way in, if this map is Wendover's.
    /// Goes out when a train pops onto Wendover's map from anywhere else, and when one is loaded in.
    /// </summary>
    private void WarnIfApproachingHome(EntityUid? map)
    {
        if (map is not { } mapUid)
            return;

        var query = AllEntityQuery<TrainWaypointComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var waypoint, out var xform))
        {
            if (!waypoint.HoldOnReturn || xform.MapUid != mapUid)
                continue;

            // Everyone hears it, so nobody standing out on the track misses it.
            _chat.DispatchGlobalAnnouncement(Loc.GetString("train-approaching-wendover"),
                Loc.GetString("train-announcement-sender"), announcementSound: ApproachSound, colorOverride: Color.Gold);
            return;
        }
    }

    // #Cythisiax Added - lets Wendover know where the train went so people know where it's headed
    /// <summary>
    /// Tells everyone the train is leaving Wendover and where it's going, but only if it's pulling out of
    /// Wendover's map toward a stop on another map. The tunnel trip at round end counts as the War Zone even
    /// though the tunnel itself is still on Wendover's map.
    /// </summary>
    private void AnnounceLeavingHome(EntityUid trainUid, TrainComponent train, TrainPlace? place, bool roundEnd = false)
    {
        if (train.AnnouncedLeaving || place is not { } where || where == TrainPlace.Wendover)
            return;

        if (FindHome(GetRoute(train.Route)) is not { } home)
            return;

        var homeMap = Transform(home.Owner).MapID;
        if (Transform(trainUid).MapID != homeMap)
            return;

        // An ordinary trip has to actually be going off Wendover's map, not just shuffling between two stops in town.
        if (!roundEnd && (train.Destination is not { } dest || TerminatingOrDeleted(dest) || Transform(dest).MapID == homeMap))
            return;

        train.AnnouncedLeaving = true;
        _chat.DispatchGlobalAnnouncement(Loc.GetString("train-leaving-wendover", ("place", where.ToString())),
            Loc.GetString("train-announcement-sender"), announcementSound: ApproachSound, colorOverride: Color.Gold);
    }

    /// <summary>
    /// True if the train is leaving Wendover's map or heading onto it. The train ride sits between Wendover
    /// and the side maps, so a hop straight between two side maps, like a random town to the Glowing Sea, skips it.
    /// With no home station loaded every hop counts, the same as before.
    /// </summary>
    // #Cythisiax Added - keeps trips between two side maps to a single ride
    private bool TouchesHome(TrainComponent train, EntityUid trainUid, EntityUid next)
    {
        if (FindHome(GetRoute(train.Route)) is not { } home)
            return true;

        var homeMap = Transform(home.Owner).MapID;
        return Transform(trainUid).MapID == homeMap || Transform(next).MapID == homeMap;
    }

    /// <summary>
    /// The end of the train ride map the train should come in at, going from where it is toward this marker.
    /// Heading east it comes in at the west end, heading west at the east end. Null if there's no ride map.
    /// </summary>
    private EntityUid? FindRideStart(TrainComponent train, EntityUid next)
    {
        if (!TryComp<TrainWaypointComponent>(next, out var nextWaypoint))
            return null;

        // Which way it's going, from the order of the marker it just left and the one it's off to.
        var east = true;
        if (train.LastMarker is { } last && TryComp<TrainWaypointComponent>(last, out var lastWaypoint))
            east = nextWaypoint.Order > lastWaypoint.Order;

        var query = AllEntityQuery<TrainRideEndComponent>();
        while (query.MoveNext(out var uid, out var end))
        {
            if (end.Route == train.Route && end.East != east && !TerminatingOrDeleted(uid))
                return uid;
        }

        return null;
    }

    /// <summary>
    /// The other end of the train ride from this one.
    /// </summary>
    private EntityUid? OtherRideEnd(EntityUid end)
    {
        if (!TryComp<TrainRideEndComponent>(end, out var comp))
            return null;

        var query = AllEntityQuery<TrainRideEndComponent>();
        while (query.MoveNext(out var uid, out var other))
        {
            if (other.Route == comp.Route && other.East != comp.East && !TerminatingOrDeleted(uid))
                return uid;
        }

        return null;
    }

    /// <summary>
    /// Got to the far end of the train ride. Round up anyone who hopped off along the way so nobody gets
    /// stranded out there, then pop out where the train was headed, still at speed.
    /// </summary>
    private void LeaveRide(Entity<TrainComponent> train)
    {
        BringStragglersAboard(train);

        var next = train.Comp.AfterRide;
        train.Comp.AfterRide = null;

        if (next is { } marker && !TerminatingOrDeleted(marker) && TryComp<TrainWaypointComponent>(marker, out var waypoint))
        {
            StartJump(train, marker, waypoint.Region, false);
            return;
        }

        // Lost track of where it was going. Head home instead.
        if (FindHome(GetRoute(train.Comp.Route)) is not { } home)
        {
            train.Comp.Target = null;
            return;
        }

        train.Comp.Destination = home.Owner;
        StartJump(train, home.Owner, home.Comp.Region, false);
    }

    /// <summary>
    /// Anyone alive or dead lying around on the train ride map who isn't on the train gets put back inside it.
    /// Ghosts are left alone. Nobody gets left behind on a map the train won't be back to for ages.
    /// </summary>
    // #Cythisiax Edited - also brings back lockers or crates someone is hiding in, player bodies and loose items
    public void BringStragglersAboard(Entity<TrainComponent> train) // #Cythisiax Edited - ride events use it too before pulling away
    {
        var trainXform = Transform(train);
        if (trainXform.MapUid is not { } map)
            return;

        var inside = new EntityCoordinates(train.Owner, new Vector2(train.Comp.AnchorTile.X + 0.5f, train.Comp.AnchorTile.Y + 0.5f));
        var stragglers = new HashSet<EntityUid>();

        // Players and player bodies. If they're inside something, the whole thing comes along.
        var mobs = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (mobs.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapUid != map || xform.GridUid == train.Owner)
                continue;

            if (!HasComp<ActorComponent>(uid) && !(TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind))
                continue;

            // A bolted down locker stays put, the person just gets pulled out of it.
            var top = TopOnGround(uid, xform);
            if (top != uid && Transform(top).Anchored)
            {
                _container.TryRemoveFromContainer(uid, true);
                top = uid;
            }

            stragglers.Add(top);
        }

        // Loose things dropped along the way, like a gun someone threw off or loot from a ride ambush.
        var items = EntityQueryEnumerator<ItemComponent, TransformComponent>();
        while (items.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapUid != map || xform.GridUid == train.Owner || xform.Anchored || _container.IsEntityInContainer(uid))
                continue;

            stragglers.Add(uid);
        }

        foreach (var uid in stragglers)
        {
            if (TerminatingOrDeleted(uid) || Transform(uid).GridUid == train.Owner)
                continue;

            _xform.SetCoordinates(uid, inside);
        }
    }

    // #Cythisiax Added - walks up from someone to whatever is sitting straight on the ground, a locker they're in for example
    private EntityUid TopOnGround(EntityUid uid, TransformComponent xform)
    {
        var top = uid;
        var topXform = xform;
        while (_container.TryGetContainingContainer((top, topXform, null), out var container))
        {
            top = container.Owner;
            topXform = Transform(top);
        }

        return top;
    }

    /// <summary>
    /// True if the train actually stops at this marker, so it should slow down on the way in.
    /// It only stops where it's headed. Markers on the way, like the bridge and the tunnel, it rolls straight past.
    /// </summary>
    private static bool StopsAt(TrainComponent train, EntityUid waypoint)
    {
        return train.Destination == waypoint;
    }

    /// <summary>
    /// The fastest the train may go with this many tiles left to the stop. At the brake distance this is
    /// the top speed, and it drops smoothly to nothing right at the stop.
    /// </summary>
    private static float BrakingSpeed(TrainComponent train, float distance)
    {
        var brakeDistance = MathF.Max(train.BrakeDistance, 1f);
        var decel = train.Speed * train.Speed / (2f * brakeDistance);
        return MathF.Sqrt(2f * decel * MathF.Max(distance, 0f));
    }

    /// <summary>
    /// Roughly how long a trip of this many tiles takes from a standstill to a standstill,
    /// counting the speed up and the slow down.
    /// </summary>
    private static float TripSeconds(TrainComponent train, float distance, float? topSpeed = null) // #Cythisiax Edited - town speed
    {
        var top = MathF.Max(topSpeed ?? train.Speed, 0.1f);
        var accel = MathF.Max(train.Acceleration, 0.01f);
        // #Cythisiax Fixed - braking is worked out from the full top speed in BrakingSpeed, so use the same here
        var fullSpeed = MathF.Max(train.Speed, 0.1f);
        var decel = fullSpeed * fullSpeed / (2f * MathF.Max(train.BrakeDistance, 1f));

        var speedUpDistance = top * top / (2f * accel);
        var slowDownDistance = top * top / (2f * decel);
        if (distance >= speedUpDistance + slowDownDistance)
            return top / accel + top / decel + (distance - speedUpDistance - slowDownDistance) / top;

        // Too short to ever reach top speed. Find the peak where speeding up meets slowing down.
        var peak = MathF.Sqrt(2f * distance * accel * decel / (accel + decel));
        return peak / accel + peak / decel;
    }

    private void Arrive(Entity<TrainComponent, PhysicsComponent> ent, Entity<TrainWaypointComponent> waypoint, TimeSpan now)
    {
        var train = ent.Comp1;
        train.LastMarker = waypoint.Owner;

        // Just a marker on the way. Carry straight on toward the next one.
        if (train.Destination != waypoint.Owner)
        {
            train.DwellUntil = now;
            return;
        }

        // Rolled into the end of round station. Park here for good.
        if (train.RoundEndTrip && HasComp<TrainRoundEndDestinationComponent>(waypoint.Owner))
        {
            Dock(ent);
            return;
        }

        if (waypoint.Comp.ArriveSound != null)
            _audio.PlayPvs(waypoint.Comp.ArriveSound, ent.Owner);

        // Got to the tunnel in time for the round end. Sit tight until the round end screen shows.
        if (train.Launching)
        {
            train.DwellUntil = now;
            return;
        }

        // Got where it was sent. Park here until an admin sends it somewhere else.
        Park(train, now);
    }

    /// <summary>
    /// Parks the train where it is until an admin sends it on.
    /// </summary>
    private static void Park(TrainComponent train, TimeSpan now)
    {
        train.TripNumber++; // #Cythisiax Added - tickets punched before this stop are used up
        train.Holding = true;
        train.DwellUntil = null;
        train.NextLaunchCheck = now;
    }

    private void TryLaunchForRoundEnd(Entity<TrainComponent, PhysicsComponent> ent, TimeSpan now)
    {
        var train = ent.Comp1;
        if (now < train.NextLaunchCheck)
            return;

        train.NextLaunchCheck = now + LaunchCheckEvery;

        if (_roundEnd.ExpectedCountdownEnd is not { } end)
            return;

        var launch = GetRoute(train.Route).FirstOrDefault(w => w.Comp.RoundEndLaunch);
        if (launch.Comp == null)
            return;

        var launchXform = Transform(launch.Owner);
        var trainXform = Transform(ent.Owner);
        if (launchXform.MapID != trainXform.MapID)
            return;

        var dest = TrainOrigin(_xform.GetWorldPosition(launchXform), train.AnchorTile);
        var distance = (dest - _xform.GetWorldPosition(trainXform)).Length();
        var tripTime = TimeSpan.FromSeconds(TripSeconds(train, distance, TopSpeedHere(ent.Owner, train))); // #Cythisiax Edited - the tunnel is in Wendover, so time it at the slower speed

        if (end - now > tripTime + LaunchSlack)
            return;

        train.Holding = false;
        train.Launching = true;
        train.DwellUntil = null;
        train.Destination = launch.Owner;
        train.Target = NextTarget(train) ?? launch.Owner;

        if (train.DepartSound != null)
            _audio.PlayPvs(train.DepartSound, ent.Owner);

        // #Cythisiax Added - the end of round trip is off to the War Zone
        AnnounceLeavingHome(ent.Owner, train, TrainPlace.WarZone, true);
    }

    /// <summary>
    /// The round end countdown got called off while the train was heading to the tunnel or waiting there.
    /// Send it back to the station to park again, as if it just came home.
    /// </summary>
    private void CancelLaunch(TrainComponent train)
    {
        train.Launching = false;

        if (FindHome(GetRoute(train.Route)) is not { } home)
        {
            train.Target = null;
            train.DwellUntil = null;
            return;
        }

        // Head back to the station, it parks there on arrival.
        train.Destination = home.Owner;

        // Parked at the tunnel. Pull away on the next tick. If it's still rolling it finishes this stretch first.
        if (train.DwellUntil != null)
            train.DwellUntil = _timing.CurTime;
    }

    /// <summary>
    /// Blacks out everyone on board, the same way the warp points do, and sets the train to pop over shortly.
    /// </summary>
    private bool StartJump(Entity<TrainComponent> train, EntityUid target, LocId? region, bool finishes) // #Cythisiax Edited - says if it started
    {
        if (TerminatingOrDeleted(target))
        {
            train.Comp.Target = null;
            return false;
        }

        // #Cythisiax Added - whatever held it up out on the ride is over once it hops
        train.Comp.RideHalted = false;
        train.Comp.RideSpeedCap = null;

        // Make sure the far map is awake before anyone lands there.
        _sideMaps.Wake(Transform(target).MapUid);

        train.Comp.JumpTarget = target;
        train.Comp.JumpAt = _timing.CurTime + BlackoutTime;
        train.Comp.JumpRegion = region;
        train.Comp.JumpFinishes = finishes;

        // No stopping. The train keeps rolling at the same speed while the screens go black.
        var blackout = new AutoWarperTravelEvent((float) FadeTime.TotalSeconds);
        foreach (var session in GetRiderSessions(train))
        {
            RaiseNetworkEvent(blackout, session.Channel);
        }

        return true;
    }

    private void FinishJump(Entity<TrainComponent, PhysicsComponent> ent, EntityUid target, TimeSpan now)
    {
        var train = ent.Comp1;
        var region = train.JumpRegion;
        var finishes = train.JumpFinishes;

        train.JumpTarget = null;
        train.JumpAt = null;
        train.JumpRegion = null;
        train.JumpFinishes = false;

        if (TerminatingOrDeleted(target) || Transform(target).MapUid is not { } mapUid || TerminatingOrDeleted(mapUid))
        {
            // The far map is gone. Forget the target so the next tick falls back to home
            // instead of blacking everyone out over and over.
            train.Target = null;

            // The round ended mid jump. Still head for the end of round station.
            if (train.RoundEndPending)
            {
                train.RoundEndPending = false;
                SendToRoundEndStation((ent.Owner, train));
            }

            return;
        }

        // Wake it again in case it dozed off during the blackout.
        _sideMaps.Wake(mapUid);

        // #Cythisiax Added - coming back onto Wendover's map, so warn everyone to get off the track
        if (Transform(ent.Owner).MapUid != mapUid)
        {
            WarnIfApproachingHome(mapUid);
            train.AnnouncedLeaving = false; // #Cythisiax Added - next time it leaves Wendover it says so again
        }

        // Move only the train grid. Riders stay parented to it and come along for free.
        var dest = TrainOrigin(_xform.GetWorldPosition(target), train.AnchorTile);
        // Keeps its speed and keeps moving the same way, it just carries on from the new spot.
        _xform.SetCoordinates(ent.Owner, new EntityCoordinates(mapUid, dest));
        _xform.SetLocalRotation(ent.Owner, Angle.Zero);

        if (region != null)
        {
            var arrival = new AutoWarperArrivalEvent(Loc.GetString(region.Value));
            foreach (var session in GetRiderSessions(ent.Owner))
            {
                RaiseNetworkEvent(arrival, session.Channel);
            }
        }

        if (finishes)
        {
            train.Target = target;
            Dock(ent);
            return;
        }

        if (TryComp<TrainWaypointComponent>(target, out var waypoint))
        {
            train.Target = target;

            // Landed right on the stop it was heading for, so pull up here instead of sliding on past.
            if (train.Destination == target)
                Stop(ent.Owner, ent.Comp2);

            Arrive(ent, (target, waypoint), now);
        }
        else if (HasComp<TrainRideEndComponent>(target))
        {
            // Just pulled onto the train ride. Head for the far end.
            train.Target = OtherRideEnd(target) ?? target;
            train.RideCount++; // #Cythisiax Added - a fresh ride, ride events get a roll
        }

        // The round ended while we were mid jump. Head off to the end of round station now that we landed.
        if (train.RoundEndPending)
        {
            train.RoundEndPending = false;
            SendToRoundEndStation((ent.Owner, train));
        }
    }

    /// <summary>
    /// Parks the train for good at the end of round station.
    /// </summary>
    private void Dock(Entity<TrainComponent, PhysicsComponent> ent)
    {
        var train = ent.Comp1;
        Stop(ent.Owner, ent.Comp2);
        train.Finished = true;
        train.Holding = false;
        train.Launching = false;
        train.RoundEndPending = false;
        train.RoundEndTrip = false;
        train.AfterRide = null;
        train.DwellUntil = null;
        Log.Info($"Train {ToPrettyString(ent.Owner)} docked at the end of round station");
    }

    /// <summary>
    /// Gibs any mob standing in a thin strip right in front of the moving train's nose.
    /// Only mobs whose middle is inside the strip count, so people on the platform beside the car are safe.
    /// </summary>
    private void RunOver(EntityUid train, TransformComponent trainXform, Vector2 direction, float stepLength)
    {
        // At full speed the train covers a fair bit each tick, so reach far enough that nobody slips through.
        var reach = MathF.Max(FrontReach, stepLength * 1.5f);
        if (!TryComp<MapGridComponent>(train, out var grid))
            return;

        var box = _xform.GetWorldMatrix(trainXform).TransformBox(grid.LocalAABB);
        Box2 strip;
        if (MathF.Abs(direction.X) >= MathF.Abs(direction.Y))
        {
            strip = direction.X > 0
                ? new Box2(box.Right - 0.25f, box.Bottom, box.Right + reach, box.Top)
                : new Box2(box.Left - reach, box.Bottom, box.Left + 0.25f, box.Top);
        }
        else
        {
            strip = direction.Y > 0
                ? new Box2(box.Left, box.Top - 0.25f, box.Right, box.Top + reach)
                : new Box2(box.Left, box.Bottom - reach, box.Right, box.Bottom + 0.25f);
        }

        _hitMobs.Clear();
        _lookup.GetEntitiesIntersecting(trainXform.MapID, strip, _hitMobs);

        foreach (var mob in _hitMobs)
        {
            // An earlier gib this tick may have already deleted this one, for example something being carried.
            if (TerminatingOrDeleted(mob) || !TryComp<MobStateComponent>(mob, out var mobState))
                continue;

            var mobXform = Transform(mob);

            // Riders, and anything tucked inside a locker or bag on board, are safe.
            if (mobXform.GridUid == train || _container.IsEntityInContainer(mob))
                continue;

            if (!strip.Contains(_xform.GetWorldPosition(mobXform)))
                continue;

            // Leave godmode mobs and on duty admins alone.
            if (HasComp<GodmodeComponent>(mob)
                || TryComp<ActorComponent>(mob, out var actor) && _admin.IsAdmin(actor.PlayerSession))
                continue;

            if (HasComp<BodyComponent>(mob))
            {
                _gibbing.Gib(mob);
                continue;
            }

            // No body to splatter, so just kill it.
            if (!_mobState.IsDead(mob, mobState))
                _mobState.ChangeMobState(mob, MobState.Dead, mobState);
        }
    }

    /// <summary>
    /// Player sessions for everyone standing on the train grid.
    /// </summary>
    private List<ICommonSession> GetRiderSessions(EntityUid train)
    {
        var list = new List<ICommonSession>();
        var query = EntityQueryEnumerator<ActorComponent, TransformComponent>();
        while (query.MoveNext(out _, out var actor, out var xform))
        {
            if (xform.GridUid == train)
                list.Add(actor.PlayerSession);
        }

        return list;
    }

    /// <summary>
    /// Works out the next marker on the way to the destination, one step east or west along the route.
    /// </summary>
    private EntityUid? NextTarget(TrainComponent train)
    {
        var route = GetRoute(train.Route);
        if (route.Count == 0)
            return null;

        // #Cythisiax Added - branch line markers only count when heading to or coming from the branch
        var onBranch = IsBranch(train.Destination) || IsBranch(train.Target) || IsBranch(train.LastMarker);
        if (!onBranch)
            route = route.Where(w => !w.Comp.Branch || w.Owner == train.Destination).ToList();

        var goal = route.FindIndex(w => w.Owner == train.Destination);
        if (goal < 0)
        {
            // Lost its destination, maybe that map went away. Go home.
            if (FindHome(route) is not { } home)
                return null;

            train.Destination = home.Owner;
            goal = route.FindIndex(w => w.Owner == home.Owner);
        }

        // Not sitting on a marker it knows, so make straight for the destination.
        var index = route.FindIndex(w => w.Owner == train.Target);
        if (index < 0 || index == goal)
            return route[goal].Owner;

        return route[index + Math.Sign(goal - index)].Owner;
    }

    // #Cythisiax Added
    private bool IsBranch(EntityUid? marker)
    {
        return marker is { } uid && TryComp<TrainWaypointComponent>(uid, out var waypoint) && waypoint.Branch;
    }

    /// <summary>
    /// Where the train grid has to sit so its anchor tile lands on the tile under the marker.
    /// </summary>
    private static Vector2 TrainOrigin(Vector2 markerWorld, Vector2i anchorTile)
    {
        var tile = new Vector2(MathF.Floor(markerWorld.X), MathF.Floor(markerWorld.Y));
        return tile - anchorTile;
    }

    private void Stop(EntityUid uid, PhysicsComponent body)
    {
        // Any stop means the next leave starts from a standstill again.
        if (TryComp<TrainComponent>(uid, out var train))
            train.CurrentSpeed = 0f;

        _physics.SetLinearVelocity(uid, Vector2.Zero, body: body);
        _physics.SetAngularVelocity(uid, 0f, body: body);
    }

    /// <summary>
    /// Every loose grid gets a shuttle component that turns it into a normal physics body.
    /// That would crash into the planet grid, so we switch that off and make the train kinematic.
    /// Kinematic bodies only move when told to and slide right over the map without colliding.
    /// </summary>
    private void MakeKinematic(EntityUid uid)
    {
        if (TryComp<ShuttleComponent>(uid, out var shuttle))
            shuttle.Enabled = false;

        if (!TryComp<PhysicsComponent>(uid, out var body))
            return;

        _physics.SetBodyType(uid, BodyType.Kinematic, body: body);
        _physics.SetBodyStatus(uid, body, BodyStatus.OnGround);
        _physics.SetFixedRotation(uid, true, body: body);
        _physics.SetLinearDamping(uid, body, 0f);
        _physics.SetAngularDamping(uid, body, 0f);
        Stop(uid, body);
    }
}
