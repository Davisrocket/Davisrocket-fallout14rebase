// #Cythisiax Added - ported from the fork's ClimbSystem edit. The fork multiplied the climb delay for a user climbing
// themselves; Wizden's AttemptClimbEvent gains DelayMultiplier for this (see needs-16a).
using Content.Shared.Climbing.Components;
using Content.Shared.Climbing.Events;

namespace Content.Shared._ft14.Traits;

public sealed partial class ClimbDelayModifierSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ClimbableComponent, AttemptClimbEvent>(OnAttemptClimb);
    }

    private void OnAttemptClimb(Entity<ClimbableComponent> ent, ref AttemptClimbEvent args)
    {
        // Only a climber moving themselves is affected, as in the fork.
        if (args.User != args.Climber || !TryComp<ClimbDelayModifierComponent>(args.User, out var modifier))
            return;

        args.DelayMultiplier *= modifier.ClimbDelayMultiplier;
    }
}
