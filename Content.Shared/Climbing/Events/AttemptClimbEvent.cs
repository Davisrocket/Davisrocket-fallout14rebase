namespace Content.Shared.Climbing.Events;

[ByRefEvent]
public record struct AttemptClimbEvent(EntityUid User, EntityUid Climber, EntityUid Climbable)
{
    public bool Cancelled;

    // #Cythisiax Added - 16a: the ClimbDelayModifier trait multiplies the time a climber needs
    public float DelayMultiplier = 1f;
}
