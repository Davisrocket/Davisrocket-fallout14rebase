// #Cythisiax Added - small trait components ported from the fork (EE Content.Shared/Traits/Assorted/Components and
// Content.Shared/Slippery/SlippableModifierComponent.cs). Each one only holds numbers; the matching system does the work.
using Content.Shared.Damage.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Traits;

/// <summary>
/// Added by traits that change when an entity falls into critical state. Server-side only, applied once on startup.
/// </summary>
[RegisterComponent]
public sealed partial class CritModifierComponent : Component
{
    /// <summary>
    /// Added to the entity's critical threshold.
    /// </summary>
    [DataField]
    public int CritThresholdModifier;
}

/// <summary>
/// Added by traits that change when an entity dies. Server-side only, applied once on startup.
/// </summary>
[RegisterComponent]
public sealed partial class DeadModifierComponent : Component
{
    /// <summary>
    /// Added to the entity's dead threshold.
    /// </summary>
    [DataField]
    public int DeadThresholdModifier;
}

/// <summary>
/// Multiplies how long the entity is knocked down and stunned by slipping. See <see cref="SlippableModifierSystem"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SlippableModifierComponent : Component
{
    [DataField]
    public float ParalyzeTimeMultiplier = 1f;
}

/// <summary>
/// Multiplies the time the entity needs to climb onto things. See <see cref="ClimbDelayModifierSystem"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ClimbDelayModifierComponent : Component
{
    [DataField]
    public float ClimbDelayMultiplier = 1f;
}

/// <summary>
/// The Self-Aware trait: gives the entity an extra examine verb on itself that reads damage like a health analyzer.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SelfAwareComponent : Component
{
    /// <summary>
    /// Damage types the entity can read exact numbers for when it examines itself.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public HashSet<ProtoId<DamageTypePrototype>> AnalyzableTypes = new();

    /// <summary>
    /// Damage groups the entity can only feel as a vague description.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public HashSet<ProtoId<DamageGroupPrototype>> DetectableGroups = new();

    /// <summary>
    /// Fractions of the critical threshold at which the group descriptions change (loc key suffix is the percentage).
    /// </summary>
    [DataField]
    public List<float> Thresholds = new() { 0.10f, 0.25f, 0.40f, 0.60f };
}
