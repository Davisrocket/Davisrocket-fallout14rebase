// #Cythisiax Added - moved out of Wizden's JobRequirements.cs unchanged
using System.Diagnostics.CodeAnalysis;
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
}
