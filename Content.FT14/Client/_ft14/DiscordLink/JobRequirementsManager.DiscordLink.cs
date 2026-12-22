// #Cythisiax Added - fork port: the client side of the Discord link job gate, so faction leader jobs grey out
// in the lobby for unlinked players. Same check as the server's DiscordLinkJobGateSystem.
using System.Diagnostics.CodeAnalysis;
using Content.Client._ft14.DiscordLink;
using Content.Shared.CCVar;
using Content.Shared.Roles;
using Robust.Shared.Utility;

namespace Content.Client.Players.PlayTimeTracking;

public sealed partial class JobRequirementsManager
{
    /// <summary>
    /// Faction leader jobs need a linked Discord, unless the player already has enough hours in that job.
    /// </summary>
    private bool CheckDiscordLink(JobPrototype job, [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = null;

        if (!job.RequiresDiscordLink
            || !_cfg.GetCVar(CCVars.MisfitsDiscordLinkEnabled)
            || IoCManager.Resolve<MisfitsDiscordLinkManager>().IsLinked
            || HasGrandfatherHours(job))
        {
            return true;
        }

        reason = FormattedMessage.FromUnformatted(Loc.GetString("discord-link-role-needs-link"));
        return false;
    }

    /// <summary>
    /// Lets the Discord link redraw the job lists when the link status changes.
    /// </summary>
    public void RefreshFromDiscordLink()
    {
        Updated?.Invoke();
    }

    // same hours check the server does for faction leader jobs
    private bool HasGrandfatherHours(JobPrototype job)
    {
        var hours = _cfg.GetCVar(CCVars.MisfitsDiscordLinkGrandfatherHours);
        return hours > 0
               && _roles.TryGetValue(job.PlayTimeTracker, out var played)
               && played >= TimeSpan.FromHours(hours);
    }
}
