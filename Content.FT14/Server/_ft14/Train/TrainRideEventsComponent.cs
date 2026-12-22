// #Cythisiax Added - Random things that can happen to the train out on the train ride.
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Train;

/// <summary>
/// The kinds of trouble the train can run into out on the ride.
/// </summary>
public enum TrainRideEventKind : byte
{
    None,
    /// <summary>Raiders have blocked the line. The train stops until the barricade is smashed.</summary>
    RaiderRoadblock,
    /// <summary>Feral ghouls wander onto the track and swarm the stopped train for a bit.</summary>
    Ghouls,
    /// <summary>The engine gives out. Someone has to wrench the engine hatch, or wait it out.</summary>
    EngineTrouble,
    /// <summary>A dust storm rolls in and the train crawls along until it passes.</summary>
    DustStorm,
}

/// <summary>
/// Put on the train car when it loads. Rolls once per ride for something to happen, and keeps track of it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TrainRideEventsComponent : Component
{
    /// <summary>
    /// Chance each ride has of something happening, from 0 to 1.
    /// </summary>
    [DataField]
    public float Chance = 0.5f;

    /// <summary>
    /// Earliest and latest it kicks off after the train pulls onto the ride.
    /// </summary>
    [DataField]
    public TimeSpan MinDelay = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long a roadblock or a broken engine holds the train before the crew sorts it out on their own.
    /// </summary>
    [DataField]
    public TimeSpan GiveUpAfter = TimeSpan.FromMinutes(2.5);

    [DataField]
    public TimeSpan GhoulTime = TimeSpan.FromSeconds(35);

    [DataField]
    public TimeSpan DustStormTime = TimeSpan.FromSeconds(25);

    [DataField]
    public float DustStormSpeed = 12f;

    [DataField]
    public EntProtoId Barricade = "N14BarricadeWoodTall";

    [DataField]
    public List<EntProtoId> Raiders = new() { "N14MobRaiderPsychoDespawning", "N14MobRRaiderPsychoRangedDespawning" };

    [DataField]
    public EntProtoId Ghoul = "N14MobGhoulFeral";

    /// <summary>
    /// The last ride number this train rolled for, so each ride only gets one roll.
    /// </summary>
    [ViewVariables]
    public int RolledRide = -1;

    /// <summary>
    /// What's about to happen on this ride, and when.
    /// </summary>
    [ViewVariables]
    public TrainRideEventKind Pending;

    [ViewVariables, AutoPausedField]
    public TimeSpan PendingAt;

    /// <summary>
    /// What's happening right now.
    /// </summary>
    [ViewVariables]
    public TrainRideEventKind Active;

    /// <summary>
    /// When the current trouble ends on its own.
    /// </summary>
    [ViewVariables, AutoPausedField]
    public TimeSpan ActiveEnds;

    /// <summary>
    /// True once the train has stopped and the trouble has shown up, like the barricade or the ghouls.
    /// </summary>
    [ViewVariables]
    public bool Arrived;

    /// <summary>
    /// The barricade pieces in the way. Once they're all gone the train goes again.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Blockers = new();

    /// <summary>
    /// Everything this event spawned, cleaned up off the ride map once the train leaves it.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Spawned = new();

    // #Cythisiax Added - after the trouble the train waits for everyone to get back on before it moves
    /// <summary>
    /// How long the train waits for people to get back aboard once the trouble is over.
    /// </summary>
    [DataField]
    public TimeSpan BoardingTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The horn goes this long before it pulls away, a last warning.
    /// </summary>
    [DataField]
    public TimeSpan BoardingHornBefore = TimeSpan.FromSeconds(10);

    /// <summary>
    /// True while the trouble is over and the train is waiting for everyone to get back on.
    /// </summary>
    [ViewVariables]
    public bool Boarding;

    [ViewVariables, AutoPausedField]
    public TimeSpan BoardingEnds;

    [ViewVariables]
    public bool BoardingHornDone;
}

/// <summary>
/// The engine hatch on the train. When the engine gives out on the ride, wrench this to get going again.
/// </summary>
[RegisterComponent]
public sealed partial class TrainEnginePanelComponent : Component
{
    [ViewVariables]
    public bool Broken;

    /// <summary>
    /// How long the repair takes, in seconds.
    /// </summary>
    [DataField]
    public float RepairTime = 6f;
}
