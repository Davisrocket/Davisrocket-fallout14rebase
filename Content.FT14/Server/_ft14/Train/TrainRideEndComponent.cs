// #Cythisiax Added - Wendover train. One end of the long train ride map the train rides between regions.
namespace Content.Server._ft14.Train;

/// <summary>
/// Sits at the west or east end of the train ride map. When the train goes from one region to another
/// it pops onto the end it's coming in from, rolls the whole length to the other end, then pops out
/// where it was really headed. Heading east it comes in at the west end, heading west at the east end.
/// </summary>
[RegisterComponent]
public sealed partial class TrainRideEndComponent : Component
{
    /// <summary>
    /// Which train route uses this ride.
    /// </summary>
    [DataField]
    public string Route = "Wendover";

    /// <summary>
    /// True for the east end of the ride, false for the west end.
    /// </summary>
    [DataField]
    public bool East;
}
