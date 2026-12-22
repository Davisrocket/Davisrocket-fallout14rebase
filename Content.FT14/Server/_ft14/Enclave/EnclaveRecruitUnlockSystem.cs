// #Misfits Add - Auto-grants Enclave entry-job whitelists to recruits once they
// bank the required EnclaveRecruit playtime.
// #Cythisiax Added - Implements the automatic unlock at 4 hours that was missing:
// the recruit system only tracked playtime via the EnclaveRecruit job; nothing
// ever granted the job whitelists when the threshold was reached.

using Content.Server.Players.JobWhitelist;
using Content.Server.Players.PlayTimeTracking;
using Content.Shared._ft14.Enclave;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Players.PlayTimeTracking;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Enclave;

/// <summary>
/// Watches Enclave recruits' playtime and grants the EnclaveEnlisted and
/// EnclaveJuniorScientist job whitelists once the EnclaveRecruit tracker
/// reaches the unlock threshold. Whitelists are persisted in the database, so
/// the unlock survives death and round restarts even though recruitment resets.
/// </summary>
public sealed partial class EnclaveRecruitUnlockSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PlayTimeTrackingManager _playTime = default!;
    [Dependency] private JobWhitelistManager _jobWhitelist = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>Playtime tracker used by the EnclaveRecruit job.</summary>
    private static readonly ProtoId<PlayTimeTrackerPrototype> EnclaveRecruitTrackerId = "EnclaveRecruit";

    /// <summary>Jobs unlocked for a recruit that hits the playtime threshold.</summary>
    private static readonly ProtoId<JobPrototype>[] UnlockJobs =
    [
        "EnclaveEnlisted",
        "EnclaveJuniorScientist",
    ];

    /// <summary>
    /// Recruit playtime required before the jobs unlock (4 hours). Keep in sync (11/14/26 Now at 2 hours)
    /// with the 14400s department time requirement on the entry job prototypes. (11/14/26 Now at 7200s)
    /// </summary>
    private static readonly TimeSpan UnlockTime = TimeSpan.FromHours(4);

    /// <summary>How often to poll tracker times while any recruit is active.</summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

    private TimeSpan _nextCheck;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;
        CheckForUnlocks();
    }

    private void CheckForUnlocks()
    {
        var query = EntityQueryEnumerator<EnclaveRecruitMindComponent>();
        while (query.MoveNext(out var mindId, out var recruit))
        {
            if (recruit.JobsGranted)
                continue;

            // #Cythisiax Edited - Wizden has no SharedMindSystem.TryGetSession; look the session up by the mind's user id.
            if (!TryComp<MindComponent>(mindId, out var mind) ||
                !_player.TryGetSessionById(mind.UserId, out var session))
            {
                continue;
            }

            if (!_playTime.TryGetTrackerTime(session, EnclaveRecruitTrackerId.Id, out var time))
                continue;

            if (time.Value < UnlockTime)
                continue;

            GrantUnlocks(mindId, session);
            recruit.JobsGranted = true;
        }
    }

    private void GrantUnlocks(EntityUid mindId, ICommonSession session)
    {
        foreach (var job in UnlockJobs)
        {
            // #Cythisiax Added - a returning recruit may already hold the whitelist; do not write it twice.
            if (!_jobWhitelist.IsWhitelisted(session.UserId, job))
                _jobWhitelist.AddWhitelist(session.UserId, job);
        }

        // Let the recruit know their service earned them the entry jobs.
        if (TryComp<MindComponent>(mindId, out var mind) && mind.CurrentEntity is { } body)
        {
            _popup.PopupEntity(
                Loc.GetString("enclave-recruit-unlocked"),
                body,
                body,
                PopupType.Medium);
        }
    }
}
