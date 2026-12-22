using Content.Shared.Damage;
using Robust.Shared.Audio;

namespace Content.Shared._ft14.ItemToggleDamageOtherOnHit;

/// <summary>
/// Swaps the thrown damage and stamina cost of a <see cref="Content.Shared.Damage.Components.DamageOtherOnHitComponent"/>
/// when the item is toggled. Falls back to the ItemToggleMeleeWeapon damage when no explicit value is given.
/// </summary>
[RegisterComponent]
public sealed partial class ItemToggleDamageOtherOnHitComponent : Component
{
    /// <summary>
    ///   The stamina cost of throwing this entity when activated.
    /// </summary>
    [DataField]
    public float? ActivatedStaminaCost;

    /// <summary>
    ///   The stamina cost of throwing this entity when deactivated.
    /// </summary>
    [DataField]
    public float? DeactivatedStaminaCost;

    /// <summary>
    ///   Damage done by this item when thrown while activated.
    /// </summary>
    [DataField]
    public DamageSpecifier? ActivatedDamage;

    /// <summary>
    ///   Damage done by this item when thrown while deactivated.
    /// </summary>
    [DataField]
    public DamageSpecifier? DeactivatedDamage;

    /// <summary>
    ///   The noise this item makes when hitting something with it on.
    /// </summary>
    [DataField]
    public SoundSpecifier? ActivatedSoundHit;

    /// <summary>
    ///   The noise this item makes when hitting something with it off.
    /// </summary>
    [DataField]
    public SoundSpecifier? DeactivatedSoundHit;
}
