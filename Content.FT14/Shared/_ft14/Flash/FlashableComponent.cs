// #Cythisiax Added - ported from fork Content.Shared/Flash/FlashableComponent.cs
using Robust.Shared.GameObjects;

namespace Content.Shared._ft14.Flash;

/// <summary>
/// Modifies how flashes affect this entity: scales the flash duration and can add eye damage on a successful flash.
/// Entities without this component are flashed normally with no modifiers.
/// Applied by the server-side FlashableSystem through Wizden's flash events.
/// </summary>
[RegisterComponent]
public sealed partial class FlashableComponent : Component
{
    /// <summary>
    /// Chance to get eye damage when flashed.
    /// </summary>
    [DataField]
    public float EyeDamageChance;

    /// <summary>
    /// How much eye damage is dealt when flashed (if the <see cref="EyeDamageChance"/> roll passes).
    /// </summary>
    [DataField]
    public int EyeDamage;

    /// <summary>
    /// How much to scale the duration of flashes against this entity.
    /// </summary>
    [DataField]
    public float DurationMultiplier = 1f;
}
