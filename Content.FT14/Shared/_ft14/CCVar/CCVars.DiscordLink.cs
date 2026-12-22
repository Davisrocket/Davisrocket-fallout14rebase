// #Cythisiax Added - fork port (Fallout14 Discord link CVars, from fork CCVars.Discord.cs)
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// How many minutes a Discord link code from the lobby stays valid.
    /// </summary>
    public static readonly CVarDef<int> MisfitsDiscordLinkCodeMinutes =
        CVarDef.Create("misfits.discord_link_code_minutes", 15, CVar.SERVERONLY);

    /// <summary>
    /// Main switch for the whole Discord link check. Turn it off on a local test server so leader jobs and
    /// admin powers work without linking. Clients see it too so the job list matches.
    /// </summary>
    public static readonly CVarDef<bool> MisfitsDiscordLinkEnabled =
        CVarDef.Create("misfits.discord_link_enabled", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Admins have to link their Discord before their admin powers switch on.
    /// </summary>
    public static readonly CVarDef<bool> MisfitsDiscordLinkRequiredForAdmins =
        CVarDef.Create("misfits.discord_link_required_for_admins", true, CVar.SERVERONLY);

    /// <summary>
    /// Players with at least this many hours in a leader job keep playing it without linking their Discord.
    /// Newer players have to link. 0 makes everyone link.
    /// </summary>
    public static readonly CVarDef<float> MisfitsDiscordLinkGrandfatherHours =
        CVarDef.Create("misfits.discord_link_grandfather_hours", 10f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Discord invite shown to players who still need to link. Empty hides it.
    /// </summary>
    public static readonly CVarDef<string> MisfitsDiscordLinkInvite =
        CVarDef.Create("misfits.discord_link_invite", "", CVar.SERVERONLY);
}
