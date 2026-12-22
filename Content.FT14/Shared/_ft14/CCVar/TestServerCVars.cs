using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.CCVar;

/// <summary>
/// Switches for the rebase test server only. All off by default, and the live config never sets them.
/// </summary>
[CVarDefs]
public sealed class TestServerCVars : CVars
{
    /// <summary>
    /// When true, every player who connects gets full admin rights, like the host user. For a test server whose
    /// database is a throwaway copy; never turn this on for live.
    /// </summary>
    public static readonly CVarDef<bool> EveryoneAdmin =
        CVarDef.Create("f14.test_everyone_admin", false, CVar.SERVERONLY);
}
