// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/CMUZLevelsCVars.Diagnostics.cs @ 6b9050983c; see ATTRIBUTION.md
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.ZLevels;

public sealed partial class CMUZLevelsCVars
{
    /// <summary>Collect detailed client render and projected-light diagnostics for cmu_zrender_debug.</summary>
    public static readonly CVarDef<bool> ClientDiagnosticsEnabled =
        CVarDef.Create("cmu.zlevels.client_diagnostics", false, CVar.CLIENTONLY);
}
