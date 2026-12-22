// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Server/ZLevels/Mapping/CMUZNetworkSourcePathsComponent.cs @ 6b9050983c; see ATTRIBUTION.md
using Robust.Shared.Utility;

namespace Content.Server._ft14.ZLevels.Mapping;

/// <summary>
/// Remembers which file each depth of a mapping zNetwork was loaded from,
/// letting znetwork-save write levels back to their original paths.
/// </summary>
[RegisterComponent]
public sealed partial class CMUZNetworkSourcePathsComponent : Component
{
    [DataField]
    public Dictionary<int, ResPath> Paths = new();
}
