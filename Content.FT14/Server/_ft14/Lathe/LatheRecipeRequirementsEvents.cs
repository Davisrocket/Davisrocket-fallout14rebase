// #Cythisiax Added - raised by LatheSystem so recipes can carry item costs.
using Content.Shared.Research.Prototypes;

namespace Content.Server._ft14.Lathe;

/// <summary>
/// Raised on a lathe right before it takes the materials for a queue request.
/// </summary>
[ByRefEvent]
public record struct LatheQueueAttemptEvent(LatheRecipePrototype Recipe, int Quantity, EntityUid? Actor, bool Cancelled = false);

/// <summary>
/// Raised on a lathe when queued copies of a recipe are refunded.
/// </summary>
[ByRefEvent]
public readonly record struct LatheRefundEvent(LatheRecipePrototype Recipe, int Quantity);
