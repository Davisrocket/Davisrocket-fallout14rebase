// #Cythisiax Added - Wendover train. A marker the train drives to, in order.
using Content.Shared._ft14.Train;
using Robust.Shared.Audio;

namespace Content.Server._ft14.Train;

/// <summary>
/// One stop on a train route. Mappers drop these on the track and number them with Order.
/// Number them west to east. The train works its way marker by marker toward whatever stop it is
/// heading for, going east or west as needed.
/// If the next marker is on a different map, or Jump is on, the train just pops over there instead of driving.
/// That is how it gets through the tunnel to another map.
/// </summary>
[RegisterComponent]
public sealed partial class TrainWaypointComponent : Component
{
    /// <summary>
    /// Which route this marker belongs to. Only markers with the same route name are used together.
    /// </summary>
    [DataField]
    public string Route = "Wendover";

    /// <summary>
    /// Where this marker sits in the route. Lower numbers come first. Gaps are fine.
    /// </summary>
    [DataField]
    public int Order;

    /// <summary>
    /// How long the train waits here before moving on. Zero means it rolls straight through.
    /// </summary>
    [DataField]
    public TimeSpan Dwell = TimeSpan.Zero;

    /// <summary>
    /// When on, the train pops straight to this marker instead of driving to it.
    /// </summary>
    [DataField]
    public bool Jump;

    /// <summary>
    /// Played on the train when it gets here, if set.
    /// </summary>
    [DataField]
    public SoundSpecifier? ArriveSound;

    /// <summary>
    /// Region name shown to everyone on board when the train jumps here, like the warp points do.
    /// </summary>
    [DataField]
    public LocId? Region;

    /// <summary>
    /// Marks the Wendover station, the train's home. The Wendover button on the train panel sends it here,
    /// and parked here it leaves on its own for the east tunnel when the round is about to end.
    /// </summary>
    [DataField]
    public bool HoldOnReturn;

    /// <summary>
    /// Marks the Glowing Sea station. The Glowing Sea button on the train panel sends the train here.
    /// </summary>
    [DataField]
    public bool Trip;

    /// <summary>
    /// Says straight out which train panel stop this marker is. Used for stops past the first three,
    /// like the random town. Left empty the old flags above decide.
    /// </summary>
    [DataField]
    public TrainPlace? Place;

    /// <summary>
    /// On a branch line, like the random towns. The train only uses branch markers when it's heading to
    /// one or coming back from one, so trips along the main line skip straight past them.
    /// </summary>
    // #Cythisiax Added - the random towns hang off Wendover on their own line
    [DataField]
    public bool Branch;

    /// <summary>
    /// The spot the train drives to just before the round ends. It times its trip so it gets here
    /// right as the round ends, then jumps to the end of round station. Used for the east tunnel.
    /// </summary>
    [DataField]
    public bool RoundEndLaunch;
}
