// #Cythisiax Added - Job tier rows in the latejoin list. Each tier row shows the open slots it holds, plus
// each job's own count under it while it's closed, and a rank dropdown when opened. A role that can't wear
// the picked rank can't be joined. Partial of Wizden's LateJoinGui, the hooks in LateJoinGui.cs call into this.

using Content.Client._ft14.FactionRank;
using Content.Client._ft14.JobTier;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Client.LateJoin
{
    public sealed partial class LateJoinGui
    {
        // tier rows per station, their open counts get redrawn when slots change
        private readonly List<(NetEntity Station, JobTierGroup Group)> _tierGroups = new();

        private FactionRankPreferenceSystem? _rankPreferences;
        private bool _rankPickersPending;

        // the rank dropdown of a tier is waiting on the server, redraw once the options come back
        private void InitJobTiers()
        {
            _rankPreferences = _entitySystem.GetEntitySystem<FactionRankPreferenceSystem>();
            _rankPreferences.OptionsUpdated += OnRankOptionsUpdated;
        }

        private void DisposeJobTiers()
        {
            if (_rankPreferences != null)
                _rankPreferences.OptionsUpdated -= OnRankOptionsUpdated;
        }

        private void OnRankOptionsUpdated(string _)
        {
            if (_rankPickersPending)
                RebuildUI();
        }

        private void ResetJobTiers()
        {
            _rankPickersPending = false;
            _tierGroups.Clear();
            _rankBlockBase.Clear();
        }

        // fills in the counts and the rank dropdowns for the tier rows of one department
        private void SetupJobTiers(
            NetEntity station,
            IEnumerable<JobTierGroup> groups,
            IReadOnlyDictionary<ProtoId<JobPrototype>, int?> slots)
        {
            if (_rankPreferences == null)
                return;

            var name = (_preferencesManager.Preferences?.SelectedCharacter as HumanoidCharacterProfile)?.Name;
            foreach (var group in groups)
            {
                _tierGroups.Add((station, group));
                RefreshTier(group, slots);
                group.SetupRank(_rankPreferences, name, out var tierPending);
                _rankPickersPending |= tierPending;
            }
        }

        private void RefreshJobTiers(IReadOnlyDictionary<NetEntity, Dictionary<ProtoId<JobPrototype>, int?>> updatedJobs)
        {
            foreach (var (station, group) in _tierGroups)
            {
                if (updatedJobs.TryGetValue(station, out var slots))
                    RefreshTier(group, slots);
            }
        }

        // roles that can't wear the tier's picked rank can't be joined, and come back when they can, unless
        // something else already shut them, like no slots or a missing whitelist
        private readonly Dictionary<JobButton, bool> _rankBlockBase = new();

        private void SetRankBlocked(JobButton button, bool blocked)
        {
            if (!_rankBlockBase.TryGetValue(button, out var wasDisabled))
            {
                wasDisabled = button.Disabled;
                _rankBlockBase[button] = wasDisabled;
            }

            button.Disabled = blocked || wasDisabled || button.Amount == 0;
        }

        // tier row shows the open slots it holds, plus each job's own count under it
        private void RefreshTier(JobTierGroup group, IReadOnlyDictionary<ProtoId<JobPrototype>, int?> slots)
        {
            var open = 0;
            var unlimited = false;
            var parts = new List<string>();

            foreach (var job in group.TierJobs)
            {
                var name = group.ShortName(job); // drops the faction word, the tier already says it
                if (group.LockedJobs.Contains(job.ID))
                {
                    parts.Add(JobTierGroup.Grey(Loc.GetString("job-tier-job-locked", ("job", name))));
                    continue;
                }

                if (!slots.TryGetValue(job.ID, out var count))
                    count = 0;

                if (count == null)
                {
                    unlimited = true;
                    parts.Add(JobTierGroup.Plain(Loc.GetString("job-tier-job-unlimited", ("job", name))));
                    continue;
                }

                open += count.Value;
                var line = Loc.GetString("job-tier-job-open", ("job", name), ("count", count.Value));
                parts.Add(count.Value == 0 ? JobTierGroup.Grey(line) : JobTierGroup.Plain(line));
            }

            group.SetHeader(unlimited
                ? Loc.GetString("job-tier-open-unlimited")
                : Loc.GetString("job-tier-open", ("count", open)));
            group.SetSummary(parts);
        }
    }
}
