// #Cythisiax Added - ported from ColonialMarines14 (CMU), where this event lives in its edit of
// Content.Shared/Movement/Systems/SharedMoverController.cs @ 6b9050983c; see ATTRIBUTION.md
namespace Content.Shared._ft14.ZLevels.Core;

/// <summary>
/// Raised on a moving entity standing on an empty tile. Z-levels set <see cref="Grounded"/> when the entity is
/// held up by something on a level below (stairs, high ground, a wall top), so it keeps normal walking friction
/// instead of the empty tile's.
/// </summary>
[ByRefEvent]
public record struct IsVirtualGroundForMovementEvent
{
    public bool Grounded;
}
