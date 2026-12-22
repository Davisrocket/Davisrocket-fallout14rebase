using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.CCVar;

/// <summary>
/// Side map switches. Side maps (Glowing Sea, War Zone, Mohave Valley, the open wastes, the train ride)
/// load next to the game map at round start. Off by default: a round runs only the game map and its own levels.
/// </summary>
[CVarDefs]
public sealed class SideMapCVars : CVars
{
    /// <summary>
    /// When false no side map loads at round start, and on demand ones (random towns) are refused too.
    /// </summary>
    public static readonly CVarDef<bool> SideMapsEnabled =
        CVarDef.Create("game.side_maps_enabled", false, CVar.SERVERONLY);
}
