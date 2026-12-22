// #Cythisiax Added - ported from fork Content.Server/Warps/WarpPointComponent.cs (ID field only)
// Wizden's shared WarpPointComponent (Location/Follow) has no unique ID, so warpers resolve destinations through this.

namespace Content.Server.Warps;

[RegisterComponent]
public sealed partial class WarpPointIdComponent : Component
{
    /// Unique (across all loaded maps) identifier for teleporting to warp points.
    [ViewVariables(VVAccess.ReadWrite)] [DataField("id")] public string? ID { get; set; }
}
