using Content.Shared.Inventory;
using Content.Shared.Whitelist; // #Cythisiax Added - Whitelist field
using Robust.Shared.GameStates;

namespace Content.Shared.Storage.Components;

/// <summary>
/// Applies an ongoing pickup area around the attached entity.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
[AutoGenerateComponentPause]
public sealed partial class MagnetPickupComponent : Component
{
    [DataField]
    [AutoPausedField]
    [AutoNetworkedField]
    public TimeSpan NextScan = TimeSpan.Zero;

    /// <summary>
    /// What container slot the magnet needs to be in to work.
    /// </summary>
    [DataField]
    public SlotFlags? SlotFlags = Inventory.SlotFlags.BELT;

    [DataField]
    public bool RequireActiveHand = false;

    [DataField]
    public float Range = 1f;

    // #Cythisiax Added - fork field: pickup filter separate from storage whitelist (wallet must only magnet currency, not ID cards)
    [DataField]
    public EntityWhitelist? Whitelist;
}
