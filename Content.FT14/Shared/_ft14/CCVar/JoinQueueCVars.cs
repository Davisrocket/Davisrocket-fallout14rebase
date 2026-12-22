// #Cythisiax Added - ported from fork Content.Shared/CCVar/CCVars.Queue.cs and the whitelist reserved slots CVar.
// Kept in its own [CVarDefs] class so no Wizden CCVars file needs editing. CVar names are unchanged from the fork.
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.CCVar;

[CVarDefs]
public sealed class JoinQueueCVars : CVars
{
    /// <summary>
    ///     Controls if the connections queue is enabled.
    ///     If enabled players are added to a queue instead of being kicked once game.soft_max_players is reached.
    /// </summary>
    public static readonly CVarDef<bool> QueueEnabled =
        CVarDef.Create("queue.enabled", true, CVar.SERVERONLY);

    /// <summary>
    ///     Extra slots above game.soft_max_players reserved for whitelisted players.
    ///     Whitelisted players can connect up to soft max + reserved slots and skip the join queue.
    /// </summary>
    public static readonly CVarDef<int> WhitelistReservedSlots =
        CVarDef.Create("game.whitelist_reserved_slots", 40, CVar.SERVERONLY | CVar.ARCHIVE); // fork default
}
