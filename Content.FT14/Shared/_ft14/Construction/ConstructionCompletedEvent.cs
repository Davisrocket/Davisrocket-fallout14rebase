// #Cythisiax Added - raised by Wizden's ConstructionSystem when a player finishes building a structure from a ghost.
namespace Content.Shared._ft14.Construction;

/// <summary>
/// Raised on a structure once a player has finished building it from a construction ghost.
/// </summary>
public sealed class ConstructionCompletedEvent(EntityUid entityUid, EntityUid? userUid) : EntityEventArgs
{
    public EntityUid EntityUid { get; } = entityUid;
    public EntityUid? UserUid { get; } = userUid;
}
