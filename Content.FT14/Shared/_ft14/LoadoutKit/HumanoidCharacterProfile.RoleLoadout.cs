// #Cythisiax Edited - Loadouts per role now live in Wizden's profile.Loadouts (one RoleLoadout per "Job<id>").
// The fork's own per-role store (hidden marker pick, RoleLoadouts/ForRoleLoadout/WithRoleLoadout) is gone; these
// are thin helpers over Wizden's RoleLoadout so the Loadout sheet and the kit system read the same data.
// Patreon picks are not per role on Wizden either, so they are not handled here.
using System.Linq; // #Cythisiax Added
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Clothing;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.LoadoutKit;

public static class F14RoleLoadoutExtensions
{
    // #Cythisiax Added - the Wizden role id for a job, "Job" + job id
    public static string RoleIdFor(string job)
    {
        return LoadoutSystem.GetJobPrototype(job);
    }

    // #Cythisiax Added - the role's own loadout set on this profile, null when none is saved for it yet
    public static RoleLoadout? RoleLoadoutFor(this HumanoidCharacterProfile profile, string job)
    {
        return profile.Loadouts.TryGetValue(RoleIdFor(job), out var loadout) ? loadout : null;
    }

    // #Cythisiax Added - every loadout pick in this role, flattened over its groups
    public static List<Loadout> RolePicks(this HumanoidCharacterProfile profile, string job)
    {
        var result = new List<Loadout>();
        if (profile.RoleLoadoutFor(job) is not { } role)
            return result;

        foreach (var group in role.SelectedLoadouts.Values)
            result.AddRange(group);

        return result;
    }

    // #Cythisiax Added - swaps out one role's whole set of picks (from the Loadout sheet). Wizden files every pick
    // under a group, so each pick goes in the first of the role's groups that lists it; picks no group lists are dropped.
    public static HumanoidCharacterProfile WithRolePicks(this HumanoidCharacterProfile profile, string job,
        IEnumerable<Loadout> picks, IPrototypeManager prototypes)
    {
        var roleId = RoleIdFor(job);
        if (!prototypes.TryIndex<RoleLoadoutPrototype>(roleId, out var roleProto))
            return profile;

        var role = new RoleLoadout(roleId);
        if (profile.RoleLoadoutFor(job) is { } old)
            role.EntityName = old.EntityName;

        foreach (var pick in picks)
        {
            foreach (var groupId in roleProto.Groups)
            {
                if (!prototypes.TryIndex(groupId, out var group) || !group.Loadouts.Contains(pick.Prototype))
                    continue;

                // #Cythisiax Fixed - a fresh RoleLoadout has no groups in it and AddLoadout throws when its group is missing,
                // so every pick made on the Loadout sheet was lost before it reached the character
                if (!role.SelectedLoadouts.TryGetValue(groupId, out var groupPicks))
                    role.SelectedLoadouts[groupId] = groupPicks = new List<Loadout>();

                // #Cythisiax Edited - matched by prototype, and the pick keeps its custom name, description and tint
                if (groupPicks.All(p => p.Prototype != pick.Prototype)
                    && role.AddLoadout(groupId, pick.Prototype, prototypes))
                    role.SelectedLoadouts[groupId][^1] = pick.Clone();
                break;
            }
        }

        return profile.WithLoadout(role);
    }

    // #Cythisiax Added - whether the role has a saved loadout set, the sheet shows the role's own picks then
    public static bool HasRoleLoadout(this HumanoidCharacterProfile profile, string job)
    {
        return profile.Loadouts.ContainsKey(RoleIdFor(job));
    }
}
