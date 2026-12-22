// #Cythisiax Added - moved out of Wizden's JobRequirements.cs unchanged
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._ft14.Roles;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.Roles;

public static partial class JobRequirements
{
    // #Cythisiax Added - fork species job lock (SpeciesPrototype.RestrictedJobs)
    public static bool TrySpeciesAllowed(
        JobPrototype job,
        HumanoidCharacterProfile? profile,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = null;
        if (profile == null
            || !protoManager.TryIndex<Content.Shared.Humanoid.Prototypes.SpeciesPrototype>(profile.Species, out var species)
            || species.RestrictedJobs == null
            || species.RestrictedJobs.Contains(job.ID))
            return true;

        reason = FormattedMessage.FromUnformatted(Loc.GetString("role-species-restricted",
            ("species", Loc.GetString(species.Name))));
        return false;
    }

    // A job whitelist skips playtime only. Sex, gender, species and the rest still apply.
    public static HashSet<JobRequirement>? WithoutTimers(HashSet<JobRequirement>? requirements)
    {
        return requirements?.Where(r => !IsTimer(r)).ToHashSet();
    }

    private static bool IsTimer(JobRequirement requirement)
    {
        return requirement switch
        {
            DepartmentTimeRequirement or RoleTimeRequirement or OverallPlaytimeRequirement
                or CharacterOverallTimeRequirement => true,
            CharacterLogicOrRequirement any => any.Requirements.Count > 0 && any.Requirements.All(IsTimer),
            _ => false,
        };
    }
}
