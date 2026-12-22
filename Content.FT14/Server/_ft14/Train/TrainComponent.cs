// #Cythisiax Added - Wendover train. Lives on the train car grid and keeps track of where it is going.
using Content.Shared._ft14.Train; // #Cythisiax Fixed - TrainPlace lives in shared, the server build broke without this
using Robust.Shared.Audio;

namespace Content.Server._ft14.Train;

/// <summary>
/// Added to the train car grid when it gets loaded. Holds where it is headed, whether it is waiting
/// at a stop, and where it is in the round end plan.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TrainComponent : Component
{
    [ViewVariables]
    public string Route = "Wendover";

    /// <summary>
    /// Top speed in tiles per second.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float Speed = 10f;

    /// <summary>
    /// How fast it picks up speed after leaving a stop, in tiles per second gained each second.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float Acceleration = 1f;

    // #Cythisiax Added - rolls through Wendover at a Brahdo's pace so people can get out of the way
    /// <summary>
    /// Top speed while the train is on Wendover's map, in tiles per second. A normal Brahdo runs at 5.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float TownSpeed = 5f;

    // #Cythisiax Added - the train ride between maps goes by much quicker
    /// <summary>
    /// Top speed out on the train ride map, in tiles per second.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float RideSpeed = 40f;

    /// <summary>
    /// How fast it picks up speed out on the train ride map.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float RideAcceleration = 8f;

    /// <summary>
    /// How many tiles out from a stop the train starts slowing down.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float BrakeDistance = 50f;

    /// <summary>
    /// Slowest it ever crawls while moving, so it never stalls just short of a stop.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float MinSpeed = 0.75f;

    /// <summary>
    /// How fast it is going right now.
    /// </summary>
    [ViewVariables]
    public float CurrentSpeed;

    [ViewVariables]
    public Vector2i AnchorTile = new(10, 2);

    [ViewVariables]
    public SoundSpecifier? DepartSound;

    // #Cythisiax Added - wheels on the track while it rolls
    /// <summary>
    /// Looping rumble played while the train moves, and the sound that's playing right now if any.
    /// </summary>
    [ViewVariables]
    public SoundSpecifier? MovingSound;

    [ViewVariables]
    public EntityUid? MovingStream;

    // #Cythisiax Added - if the rumble fails to start it waits a moment before trying again instead of every tick
    [ViewVariables, AutoPausedField]
    public TimeSpan NextMovingSoundTry;

    // #Cythisiax Added - counts every stop the train parks at, a ticket is only good for the leg it was punched on
    /// <summary>
    /// Goes up by one every time the train parks at a stop. Tickets punched on an older number are used up.
    /// </summary>
    [ViewVariables]
    public int TripNumber;

    // #Cythisiax Added - lets ride events know when a fresh ride starts
    /// <summary>
    /// Goes up by one every time the train pulls onto the train ride map.
    /// </summary>
    [ViewVariables]
    public int RideCount;

    // #Cythisiax Added - ride events can stop the train or slow it down out on the ride
    /// <summary>
    /// While true the train brakes to a stop out on the train ride and waits there.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool RideHalted;

    /// <summary>
    /// A lower top speed for the train ride while something like a dust storm is going on. Null means normal speed.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float? RideSpeedCap;

    /// <summary>
    /// How fast the train brakes when a ride event stops it, in tiles per second lost each second.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float RideBrake = 6f;

    // #Cythisiax Added - a one minute heads up before the train pulls out
    /// <summary>
    /// Where the train is going once the departure countdown runs out, and when it runs out.
    /// Null when no countdown is going.
    /// </summary>
    [ViewVariables]
    public TrainPlace? CountdownPlace;

    [ViewVariables, AutoPausedField] // #Cythisiax Fixed - pausing the map pauses the countdown too
    public TimeSpan? CountdownEnds;

    /// <summary>
    /// How many seconds were left at the last countdown call out, so each one only goes out once.
    /// </summary>
    [ViewVariables]
    public int CountdownLastCall;

    // #Cythisiax Added - so pulling away from a second stop in Wendover doesn't shout it twice
    /// <summary>
    /// True once Wendover has been told this train is leaving. Clears every time the train hops to another map.
    /// </summary>
    [ViewVariables]
    public bool AnnouncedLeaving;

    /// <summary>
    /// The marker the train is driving to, or sitting at while it waits.
    /// </summary>
    [ViewVariables]
    public EntityUid? Target;

    /// <summary>
    /// The stop the train is working its way to, marker by marker. It can sit east or west of the train,
    /// the train just heads whichever way gets it there.
    /// </summary>
    [ViewVariables]
    public EntityUid? Destination;

    /// <summary>
    /// Set while the train is parked at a stop. When the time is up it leaves.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite), AutoPausedField]
    public TimeSpan? DwellUntil;

    /// <summary>
    /// Parked where an admin sent it. It sits there until it's sent somewhere else.
    /// At Wendover it also leaves on its own when the round end countdown says it is time to go.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool Holding;

    /// <summary>
    /// Driving to, or parked at, the round end launch spot, waiting for the round to end.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool Launching;

    /// <summary>
    /// The train made it to the end of round station. It never moves again.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool Finished;

    /// <summary>
    /// While the riders' screens are black, this is where the train is about to pop to.
    /// </summary>
    [ViewVariables]
    public EntityUid? JumpTarget;

    /// <summary>
    /// When the jump happens, a moment after the screens go black.
    /// </summary>
    [ViewVariables, AutoPausedField]
    public TimeSpan? JumpAt;

    /// <summary>
    /// Region name to show once the jump lands.
    /// </summary>
    [ViewVariables]
    public LocId? JumpRegion;

    /// <summary>
    /// True when the pending jump is the round end one, so the train stops for good afterwards.
    /// </summary>
    [ViewVariables]
    public bool JumpFinishes;

    /// <summary>
    /// The round ended while the train was mid jump. It heads to the end of round station once it lands.
    /// </summary>
    [ViewVariables]
    public bool RoundEndPending;

    /// <summary>
    /// Rides the long train ride map whenever it goes between regions.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool UseRide = true;

    /// <summary>
    /// While on the train ride map, the marker it pops out at once it reaches the far end of the ride.
    /// </summary>
    [ViewVariables]
    public EntityUid? AfterRide;

    /// <summary>
    /// The last route marker the train got to or rolled past. Tells which way it's going when it leaves a region.
    /// </summary>
    [ViewVariables]
    public EntityUid? LastMarker;

    /// <summary>
    /// Heading to the end of round station for the round end. Arriving there parks it for good.
    /// </summary>
    [ViewVariables]
    public bool RoundEndTrip;

    /// <summary>
    /// Next time a parked or launching train looks at the round end countdown.
    /// </summary>
    [ViewVariables, AutoPausedField]
    public TimeSpan NextLaunchCheck;
}
