using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.CCVar;

/// <summary>
/// CVars for the ghost's "Return to round" button.
/// </summary>
[CVarDefs]
public sealed class GhostRespawnCVars : CVars
{
    /// <summary>
    /// Minutes a player must be a ghost before they can return to the lobby.
    /// </summary>
    public static readonly CVarDef<double> GhostRespawnTime =
        CVarDef.Create("ghost.respawn_time", 5d, CVar.SERVERONLY);
}
