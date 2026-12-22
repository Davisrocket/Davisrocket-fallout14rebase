// #Cythisiax Added - Power armour station: where frames dock and parts are fitted. Assembly only, not crafting.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// A structure that holds at most one empty frame. While docked, parts can be fitted and removed.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PowerArmorStationComponent : Component
{
    /// <summary>How close (in tiles) an empty frame must be to dock.</summary>
    [DataField]
    public float DockRange = 1.5f;

    /// <summary>The frame docked here. Set by the frame system.</summary>
    [DataField, AutoNetworkedField]
    public EntityUid? DockedFrame;
}
