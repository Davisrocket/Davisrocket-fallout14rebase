using Robust.Shared.GameObjects;

namespace Content.Server._ft14.TribalHunt;

/// <summary>
/// Marks creatures spawned as part of a tribal minor hunt pack.
/// </summary>
[RegisterComponent]
public sealed partial class MinorHuntCreatureComponent : Component
{
    // #Cythisiax Removed - HuntSessionId was never read by anything

    /// <summary>
    /// Creature name used for hunt tracker text and map labels.
    /// </summary>
    [DataField]
    public string CreatureName = "prey";

    /// <summary>
    /// Whether this target should appear on tribe tactical feeds.
    /// </summary>
    [DataField]
    public bool RevealLocation = true;
}
