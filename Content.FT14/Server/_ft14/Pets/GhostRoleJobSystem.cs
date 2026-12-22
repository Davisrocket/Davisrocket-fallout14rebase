// #Cythisiax Added - ported from fork Content.Server/_Misfits/Pets/GhostRoleJobSystem.cs
// #Misfits Add - When a mind is attached to an entity that has a
// GhostRoleJobComponent, this system adds a job role to the mind
// so that playtime is tracked under the specified job's playTimeTracker.
// #Cythisiax Edited - Wizden has no JobComponent; job roles are JobRoleComponent via MindAddJobRole.

using Content.Shared._ft14.Pets;
using Content.Shared.Mind.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;

namespace Content.Server._ft14.Pets;

public sealed partial class GhostRoleJobSystem : EntitySystem
{
    [Dependency] private SharedRoleSystem _roles = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GhostRoleJobComponent, MindAddedMessage>(OnMindAdded);
    }

    private void OnMindAdded(EntityUid uid, GhostRoleJobComponent component, MindAddedMessage args)
    {
        // The mind was just attached to this entity. Add the job role to the mind
        // so that playtime tracking picks it up via the job's playTimeTracker.
        var mindId = args.Mind.Owner;

        // Don't add a duplicate job if one already exists on the mind
        if (_roles.MindHasRole<JobRoleComponent>(mindId))
            return;

        _roles.MindAddJobRole(mindId, args.Mind.Comp, silent: true, jobPrototype: component.Job);
    }
}
