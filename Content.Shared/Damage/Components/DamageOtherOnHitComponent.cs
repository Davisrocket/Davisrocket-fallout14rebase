using Content.Shared.Damage.Systems;

namespace Content.Shared.Damage.Components;

/// <summary>
/// Makes this entity deal damage when thrown at something.
/// </summary>
[RegisterComponent]
[Access(typeof(SharedDamageOtherOnHitSystem))]
public sealed partial class DamageOtherOnHitComponent : Component
{
    /// <summary>
    /// Whether to ignore damage modifiers.
    /// </summary>
    [DataField]
    public bool IgnoreResistances = false;

    /// <summary>
    /// The damage amount to deal on hit.
    /// </summary>
    // #Cythisiax Edited - not required: fork (EE) saves kept only the hit sound, because EE fell back to the item's melee
    // damage. Required made those saved items fail to load. Empty takes the melee damage at startup, as in the fork.
    [DataField]
    public DamageSpecifier Damage = new();

    // #Cythisiax Added - fork throw stamina cost: stamina the thrower spends to throw this. A thrower without enough
    // stamina left before stamcrit cannot throw it.
    [DataField]
    public float StaminaCost = 3.5f;

    // #Cythisiax Added - fork soundHit: played on a thrown hit instead of the target's impact sound
    [DataField]
    public Robust.Shared.Audio.SoundSpecifier? SoundHit;

}
