using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Radio;

/// <summary>
/// Marks a radio tower that must be activated before the public Wasteland
/// radio channel can be used.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RadioTowerComponent : Component
{
    /// <summary>
    /// Whether a player has brought this tower online during the current round.
    /// </summary>
    // #Cythisiax Edited - networked so the Dirty() in RadioTowerSystem reaches clients (Wizden component pattern)
    [AutoNetworkedField]
    public bool Activated;
}
