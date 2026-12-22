// #Cythisiax Added - ported from fallout14 Content.Server/Nyanotrasen/Abilities/Oni/OniComponent.cs
using Content.Shared.Damage;

namespace Content.Server._ft14.Oni;

/// <summary>
/// Oni hit harder in melee: every swing, bare-handed or with a held weapon, gets these damage modifiers.
/// </summary>
[RegisterComponent]
public sealed partial class OniComponent : Component
{
    [DataField("modifiers", required: true)]
    public DamageModifierSet MeleeModifiers = default!;
}

/// <summary>
/// Put on an item while an Oni holds it, so its melee damage event can find the Oni.
/// </summary>
[RegisterComponent]
public sealed partial class HeldByOniComponent : Component
{
    [ViewVariables]
    public EntityUid Holder;
}
