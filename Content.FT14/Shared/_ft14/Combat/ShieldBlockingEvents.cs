// #Cythisiax Added - raised by Wizden's BlockingSystem when a shield is actually raised or lowered, so the
// blocking chat lines react to the action and not to equip/drop noise. Ported from the fork's BlockingSystem.
namespace Content.Shared._ft14.Combat;

[ByRefEvent]
public readonly record struct ShieldBlockingStartedEvent(EntityUid User, EntityUid Item);

[ByRefEvent]
public readonly record struct ShieldBlockingStoppedEvent(EntityUid User, EntityUid Item);
