// #Cythisiax Edited - ported from fork Content.Shared/_Misfits/Traits/GibModifierComponent.cs. SeverThresholdMultiplier is
// dropped: nubody has no limb severing by damage.
namespace Content.Shared._ft14.Traits;

/// <summary>
/// Changes how easily an entity is gibbed. Added by traits (Bloody Mess, Adamantium Skeleton).
/// </summary>
[RegisterComponent]
public sealed partial class GibModifierComponent : Component
{
    /// <summary>
    /// Multiplier on the damage that triggers the gib thresholds of the entity's Destructible.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadWrite)]
    public float GibThresholdMultiplier = 1f;

    /// <summary>
    /// The entity is given <see cref="UngibbableComponent"/>. When false the component is removed instead, so Bloody Mess
    /// makes a normally ungibbable character gibbable again.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadWrite)]
    public bool Ungibbable = false;
}
