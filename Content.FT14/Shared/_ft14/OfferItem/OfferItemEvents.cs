// #Cythisiax Added - ported from the fork
using Content.Shared.Alert;

namespace Content.Shared._ft14.OfferItem;

/// <summary>
/// The receiver clicked the offer alert.
/// </summary>
public sealed partial class AcceptOfferAlertEvent : BaseAlertEvent;

/// <summary>
/// Raised on the giver after an offered item was taken.
/// </summary>
[ByRefEvent]
public readonly record struct OfferItemGivenEvent(EntityUid Item, EntityUid Receiver);
