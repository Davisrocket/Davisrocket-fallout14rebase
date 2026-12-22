// #Cythisiax Added - lets fork traits change topical strength and speed
namespace Content.Shared.Medical.Healing;

/// <summary>
/// Raised on whoever uses a healing item. Both values are multipliers, 1 being unchanged.
/// </summary>
[ByRefEvent]
public record struct GetHealingModifiersEvent(float Speed, float Healing);
