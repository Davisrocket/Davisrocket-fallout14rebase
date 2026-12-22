// #Cythisiax Added - fork port (Fallout14 Discord link job gate), on Wizden's job-gating events (as JobWhitelistSystem).
// Faction leader jobs (the ones with requiresDiscordLink) need a linked Discord, so round start skips these jobs
// and late join refuses them. Players who already have enough hours in that job
// (misfits.discord_link_grandfather_hours) are let through. misfits.discord_link_enabled turns the whole gate off.
using System.Collections.Immutable;
using Content.Server.GameTicking.Events;
using Content.Server.Players.PlayTimeTracking;
using Content.Server.Station.Events;
using Content.Shared.CCVar;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._ft14.DiscordLink;

public sealed partial class DiscordLinkJobGateSystem : EntitySystem
{
    [Dependency] private MisfitsDiscordLinkManager _link = default!;
    [Dependency] private PlayTimeTrackingManager _playTime = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private ImmutableHashSet<ProtoId<JobPrototype>> _gatedJobs = ImmutableHashSet<ProtoId<JobPrototype>>.Empty;

    public override void Initialize()
    {
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<StationJobsGetCandidatesEvent>(OnGetCandidates);
        SubscribeLocalEvent<IsRoleAllowedEvent>(OnIsRoleAllowed);
        SubscribeLocalEvent<GetDisallowedJobsEvent>(OnGetDisallowedJobs);

        CacheJobs();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs ev)
    {
        if (ev.WasModified<JobPrototype>())
            CacheJobs();
    }

    private void OnGetCandidates(ref StationJobsGetCandidatesEvent ev)
    {
        if (_link.IsLinked(ev.Player))
            return;

        _player.TryGetSessionById(ev.Player, out var session);
        for (var i = ev.Jobs.Count - 1; i >= 0; i--)
        {
            if (IsBlocked(session, ev.Jobs[i]))
                ev.Jobs.RemoveSwap(i);
        }
    }

    private void OnIsRoleAllowed(ref IsRoleAllowedEvent ev)
    {
        if (ev.Jobs is null || _link.IsLinked(ev.Player.UserId))
            return;

        foreach (var job in ev.Jobs)
        {
            if (IsBlocked(ev.Player, job))
                ev.Cancelled = true;
        }
    }

    private void OnGetDisallowedJobs(ref GetDisallowedJobsEvent ev)
    {
        if (_link.IsLinked(ev.Player.UserId))
            return;

        foreach (var job in _gatedJobs)
        {
            if (IsBlocked(ev.Player, job))
                ev.Jobs.Add(job);
        }
    }

    // a leader job is blocked for an unlinked player unless they already put enough hours into it
    private bool IsBlocked(ICommonSession? session, ProtoId<JobPrototype> job)
    {
        if (!_cfg.GetCVar(CCVars.MisfitsDiscordLinkEnabled) || !_gatedJobs.Contains(job))
            return false;

        var hours = _cfg.GetCVar(CCVars.MisfitsDiscordLinkGrandfatherHours);
        if (hours <= 0 || session == null || !ProtoMan.Resolve(job, out var proto))
            return true;

        if (!_playTime.TryGetTrackerTimes(session, out var times)
            || !times.TryGetValue(proto.PlayTimeTracker, out var played))
            return true;

        return played < TimeSpan.FromHours(hours);
    }

    private void CacheJobs()
    {
        var builder = ImmutableHashSet.CreateBuilder<ProtoId<JobPrototype>>();
        foreach (var job in ProtoMan.EnumeratePrototypes<JobPrototype>())
        {
            if (job.RequiresDiscordLink)
                builder.Add(job.ID);
        }

        _gatedJobs = builder.ToImmutable();
    }
}
