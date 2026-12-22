// #Cythisiax Added - The fork's EE loadout requirements as Wizden loadout effects (Tools/f14port/loadouts.py).
// Wizden effects see the role loadout being edited, so job and department checks read the job from its id
// ("Job" + job id). Time requirements use Wizden's own JobRequirementLoadoutEffect instead.
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Preferences.Loadouts.Effects;
using Content.Shared.Roles;
using Content.Shared.Traits;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Loadouts;

public static class F14LoadoutRole
{
    /// <summary>The job a role loadout belongs to, or null for a non-job role loadout.</summary>
    public static string? JobOf(RoleLoadout loadout)
    {
        var id = loadout.Role.Id;
        return id.StartsWith("Job", StringComparison.Ordinal) ? id[3..] : null;
    }
}

/// <summary>Only (or, inverted, never) these jobs.</summary>
public sealed partial class F14JobLoadoutEffect : LoadoutEffect
{
    [DataField(required: true)]
    public List<ProtoId<JobPrototype>> Jobs = new();

    [DataField]
    public bool Inverted;

    public override bool Validate(HumanoidCharacterProfile profile, RoleLoadout loadout, ICommonSession? session,
        IDependencyCollection collection, [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var job = F14LoadoutRole.JobOf(loadout);
        var listed = job != null && Jobs.Any(j => j.Id == job);
        if (listed != Inverted)
        {
            reason = null;
            return true;
        }

        reason = FormattedMessage.FromUnformatted(Loc.GetString(Inverted
            ? "f14-loadout-effect-job-excluded"
            : "f14-loadout-effect-job-only"));
        return false;
    }
}

/// <summary>Only (or, inverted, never) jobs of these departments.</summary>
public sealed partial class F14DepartmentLoadoutEffect : LoadoutEffect
{
    [DataField(required: true)]
    public List<ProtoId<DepartmentPrototype>> Departments = new();

    [DataField]
    public bool Inverted;

    public override bool Validate(HumanoidCharacterProfile profile, RoleLoadout loadout, ICommonSession? session,
        IDependencyCollection collection, [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var protos = collection.Resolve<IPrototypeManager>();
        var job = F14LoadoutRole.JobOf(loadout);
        var listed = job != null && Departments.Any(d =>
            protos.TryIndex(d, out var dept) && dept.Roles.Any(r => r.Id == job));
        if (listed != Inverted)
        {
            reason = null;
            return true;
        }

        reason = FormattedMessage.FromUnformatted(Loc.GetString(Inverted
            ? "f14-loadout-effect-department-excluded"
            : "f14-loadout-effect-department-only"));
        return false;
    }
}

/// <summary>Only (or, inverted, never) these species. Wizden's SpeciesLoadoutEffect has no inverted form.</summary>
public sealed partial class F14SpeciesLoadoutEffect : LoadoutEffect
{
    [DataField(required: true)]
    public List<ProtoId<SpeciesPrototype>> Species = new();

    [DataField]
    public bool Inverted;

    public override bool Validate(HumanoidCharacterProfile profile, RoleLoadout loadout, ICommonSession? session,
        IDependencyCollection collection, [NotNullWhen(false)] out FormattedMessage? reason)
    {
        // #Cythisiax Fixed - a robot slot role picks its body at spawn, so the lobby character's species says
        // nothing there. Judge by the role's loadout species instead (issue 216)
        var species = collection.Resolve<IPrototypeManager>().TryIndex(loadout.Role, out var role)
                      && role.F14LoadoutSpecies is { } roleSpecies
            ? roleSpecies
            : profile.Species;

        if (Species.Contains(species) != Inverted)
        {
            reason = null;
            return true;
        }

        reason = FormattedMessage.FromUnformatted(Loc.GetString("loadout-group-species-restriction"));
        return false;
    }
}

/// <summary>Needs (or, inverted, must not have) one of these traits.</summary>
public sealed partial class F14TraitLoadoutEffect : LoadoutEffect
{
    [DataField(required: true)]
    public List<ProtoId<TraitPrototype>> Traits = new();

    [DataField]
    public bool Inverted;

    public override bool Validate(HumanoidCharacterProfile profile, RoleLoadout loadout, ICommonSession? session,
        IDependencyCollection collection, [NotNullWhen(false)] out FormattedMessage? reason)
    {
        if (Traits.Any(t => profile.TraitPreferences.Contains(t)) != Inverted)
        {
            reason = null;
            return true;
        }

        reason = FormattedMessage.FromUnformatted(Loc.GetString(Inverted
            ? "f14-loadout-effect-trait-excluded"
            : "f14-loadout-effect-trait-needed"));
        return false;
    }
}
