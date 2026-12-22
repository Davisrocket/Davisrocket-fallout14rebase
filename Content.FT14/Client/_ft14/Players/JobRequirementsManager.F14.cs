// #Cythisiax Added - moved out of Wizden's JobRequirementsManager.cs unchanged
using System.Diagnostics.CodeAnalysis;
using Content.Shared.CCVar;
using Content.Shared.Players;
using Content.Shared.Players.JobWhitelist;
using Content.Shared.Players.PlayTimeTracking;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Client;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Players.PlayTimeTracking;

public sealed partial class JobRequirementsManager
{
    // #Cythisiax Added - fork species gates: a species unlocks for players whitelisted for its JobWhitelistUnlock job
    public bool IsJobWhitelisted(string jobId)
    {
        return _jobWhitelists.Contains(jobId);
    }

    // #Cythisiax Added - fork job hide flags: whether the job is left out of the job lists entirely
    public bool IsJobHidden(JobPrototype job, HumanoidCharacterProfile? profile)
    {
        if ((job.HideWithoutJobWhitelist || job.HideWithoutWhitelist) && !_jobWhitelists.Contains(job.ID))
            return true;

        return job.HideIfPlaytimeRequirementsNotMet && !IsAllowed(job, profile, out _);
    }
}
