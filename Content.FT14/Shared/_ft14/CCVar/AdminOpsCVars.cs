// #Cythisiax Added - ported from fork Content.Shared/CCVar/CCVars.Watchdog.cs
// Kept in its own [CVarDefs] class so no Wizden CCVars file needs editing.
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.CCVar;

[CVarDefs]
public sealed class AdminOpsCVars : CVars
{
    /// <summary>
    /// API token used by the server to ask SS14.Watchdog to check for and stage a new build.
    /// This is intentionally server-only and confidential; it must never reach clients.
    /// </summary>
    public static readonly CVarDef<string> WatchdogDeployApiToken =
        CVarDef.Create("misfits.deploy_api_token", string.Empty, CVar.SERVERONLY | CVar.CONFIDENTIAL);
}
