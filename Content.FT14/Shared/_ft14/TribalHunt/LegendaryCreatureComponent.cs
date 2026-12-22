using Robust.Shared.GameObjects;
namespace Content.Shared._ft14.TribalHunt;

/// <summary>
/// Marks an entity as a Legendary creature spawned during tribal hunts.
/// Tracks creature state for hunt completion and loot coordination.
/// </summary>
// #Cythisiax Changed - no longer networked, nothing on the client reads it
[RegisterComponent]
public sealed partial class LegendaryCreatureComponent : Component
{
    // #Cythisiax Removed - HuntSessionId was never read by anything

    /// <summary>
    /// Creature name for notifications and indicators.
    /// </summary>
    [DataField]
    public string CreatureName = "Legendary Beast";

    /// <summary>
    /// Number of legendary leather drops on death.
    /// </summary>
    [DataField]
    public int LeatherDropCount = 3;

    /// <summary>
    /// Whether creature location should be revealed to tribe members.
    /// </summary>
    [DataField]
    public bool RevealLocation = true;
}
