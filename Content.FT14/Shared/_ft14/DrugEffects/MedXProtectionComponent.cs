// #Misfits Change /Add:/ Temporary damage-resistance status used by Med-X style chems.
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.DrugEffects;

/// <summary>
///     Applies a temporary damage modifier set while the status effect is active.
/// </summary>
[RegisterComponent]
public sealed partial class MedXProtectionComponent : Component
{
    [DataField("modifier")]
    public ProtoId<DamageModifierSetPrototype> Modifier = "N14MedXProtection";
}
