// #Cythisiax Added - lets a stat system veto scoping without the scope depending on it.
namespace Content.Shared._ft14.Scope;

/// <summary>
/// Raised (directed at the user and broadcast) before they look through a scope that has a Perception requirement.
/// Set <see cref="Cancelled"/> when the user's Perception is below <see cref="Required"/>.
/// </summary>
[ByRefEvent]
public record struct ScopePerceptionCheckEvent(EntityUid User, int Required)
{
    public bool Cancelled;
}
