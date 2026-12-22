using Robust.Shared.GameStates;

namespace Content.Shared.Warps;

/// <summary>
/// Allows ghosts etc to warp to this entity by name.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class WarpPointComponent : Component
{
    [DataField]
    public LocId? Location;

    /// <summary>
    /// If true, ghosts warping to this entity will begin following it.
    /// </summary>
    [DataField]
    public bool Follow;

    // #Cythisiax Added - fork warp id: fork maps and bunker saves keep a ladder's landing id here (id: Vault-22).
    // Without the field the loader dropped it and every ladder and elevator led nowhere.
    /// <summary>
    /// Unique id that warpers (ladders, elevators) use to land on this entity.
    /// </summary>
    [DataField("id")]
    public string? ID;
}
