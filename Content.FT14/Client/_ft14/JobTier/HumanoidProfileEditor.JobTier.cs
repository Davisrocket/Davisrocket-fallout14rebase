// #Cythisiax Added - Job tier rows in the lobby job list. NCRA jobs sit inside Officer, NCO and Enlisted
// rows, and the right side of each row says which of its jobs you've set a priority on, so you can tell
// at a glance without opening it. Opening a row shows a rank dropdown on top, roles that can't wear the
// picked rank go grey with the reason, but their priority can still be set since that's saved per job.
// In tiers where each job is a rank, like the Brotherhood castes or a Legion ladder, picking a rank
// moves your priority over to that job. Otherwise looks only, the priorities still go on each job like always.
// Partial of Wizden's editor, the hooks in HumanoidProfileEditor.Roles.cs call into this.

using Content.Client._ft14.FactionRank;
using Content.Client._ft14.JobTier;
using Content.Shared.Preferences;
using Content.Shared.Roles;

namespace Content.Client.Lobby.UI
{
    public sealed partial class HumanoidProfileEditor
    {
        private readonly List<JobTierGroup> _jobTierGroups = new();

        private FactionRankPreferenceSystem? _rankPreferences;

        // kept so Dispose can unhook it; a closed editor must not rebuild its job list
        private Action<string>? _rankOptionsHandler;

        private FactionRankPreferenceSystem RankPreferences
        {
            get
            {
                if (_rankPreferences != null)
                    return _rankPreferences;

                _rankPreferences = _entManager.System<FactionRankPreferenceSystem>();
                _rankOptionsHandler = name =>
                {
                    if (!Disposed && Profile?.Name == name)
                        RefreshJobs();
                };
                _rankPreferences.OptionsUpdated += _rankOptionsHandler;
                return _rankPreferences;
            }
        }

        private void SetupTierRanks(IEnumerable<JobTierGroup> groups)
        {
            // the group wants string keys, Wizden's profile keys priorities by ProtoId
            var priorities = new Dictionary<string, JobPriority>();
            if (Profile != null)
            {
                foreach (var (job, priority) in Profile.JobPriorities)
                    priorities[job.Id] = priority;
            }

            foreach (var group in groups)
            {
                group.OnRankJobPicked = OnTierRankJobPicked;
                group.SetupRank(RankPreferences, Profile?.Name, out _, priorities);
            }
        }

        // in a tier where each job is a rank, picking a rank moves the ladder's priority onto that job
        private void OnTierRankJobPicked(IReadOnlyList<JobPrototype> ladder, JobPrototype picked)
        {
            if (Profile == null)
                return;

            var best = JobPriority.Never;
            foreach (var job in ladder)
            {
                if (Profile.JobPriorities.TryGetValue(job.ID, out var priority) && priority > best)
                    best = priority;
            }

            if (best == JobPriority.Never)
                return;

            // the others first, then the picked job last so a High on it stays the one High
            var profile = Profile;
            foreach (var job in ladder)
            {
                if (job.ID != picked.ID)
                    profile = profile.WithJobPriority(job.ID, JobPriority.Never);
            }

            Profile = profile.WithJobPriority(picked.ID, best);
            ReloadPreview();
            UpdateJobPriorities();
            SetDirty();
        }

        private void UpdateJobTierSummaries()
        {
            foreach (var group in _jobTierGroups)
            {
                var parts = new List<string>();
                foreach (var job in group.TierJobs)
                {
                    if (Profile == null || !Profile.JobPriorities.TryGetValue(job.ID, out var priority)
                        || priority == JobPriority.Never)
                        continue;

                    var priorityName = Loc.GetString($"humanoid-profile-editor-job-priority-{priority.ToString().ToLowerInvariant()}-button");
                    parts.Add(Loc.GetString("job-tier-job-priority", ("job", group.ShortName(job)), ("priority", priorityName)));
                }

                group.SetHeader(parts.Count == 0 ? null : string.Join("  ·  ", parts));
            }
        }

        // called from the editor's Dispose
        private void DisposeJobTier()
        {
            if (_rankPreferences != null && _rankOptionsHandler != null)
                _rankPreferences.OptionsUpdated -= _rankOptionsHandler;

            _rankOptionsHandler = null;
            _rankPreferences = null;
        }
    }
}
