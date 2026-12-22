// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/CMUZLevelsCVars.ProjectedLighting.cs @ 6b9050983c; see ATTRIBUTION.md
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.ZLevels;

public sealed partial class CMUZLevelsCVars
{
    /// <summary>Maximum live projected entities across all receiving maps, including visibility fades.</summary>
    public static readonly CVarDef<int> MaxProjectedLightsGlobal =
        CVarDef.Create("cmu.zlevels.projected_lighting_max_global", 128, CVar.CLIENTONLY | CVar.ARCHIVE);
}
