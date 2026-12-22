// #Cythisiax Added - ported from fork Content.Shared/DoAfter/DoAfterEndedEvent.cs (raised by SharedDoAfterSystem, marked)
namespace Content.Shared.DoAfter;

/// <summary>
/// Raised on a do-after's user whenever any of its do-afters finishes or is cancelled.
/// </summary>
[ByRefEvent]
public readonly record struct DoAfterEndedEvent(EntityUid User, EntityUid? Target, bool Cancelled);
