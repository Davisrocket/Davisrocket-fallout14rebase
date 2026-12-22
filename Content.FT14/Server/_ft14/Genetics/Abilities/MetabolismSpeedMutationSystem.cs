// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Edited - EE multiplied each metaboliser's UpdateInterval directly. Wizden owns that through
// GetMetabolicMultiplierEvent + MetabolizerSystem.UpdateMetabolicMultiplier, so the mutation now feeds the event.

using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared._ft14.Genetics.Mutations;
using Content.Shared.Body.Events;
using Content.Shared.Metabolism;

namespace Content.Server._ft14.Genetics.Abilities;

public sealed partial class MetabolismSpeedMutationSystem : EntitySystem
{
    [Dependency] private MetabolizerSystem _metabolizer = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MetabolismSpeedMutationComponent, MutationAddedEvent>(OnAdded);
        SubscribeLocalEvent<MetabolismSpeedMutationComponent, MutationRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<MutatableComponent, GetMetabolicMultiplierEvent>(OnGetMultiplier);
    }

    private void OnAdded(Entity<MetabolismSpeedMutationComponent> ent, ref MutationAddedEvent args)
    {
        ent.Comp.Active = true;
        _metabolizer.UpdateMetabolicMultiplier(args.Target);
    }

    private void OnRemoved(Entity<MetabolismSpeedMutationComponent> ent, ref MutationRemovedEvent args)
    {
        ent.Comp.Active = false;
        _metabolizer.UpdateMetabolicMultiplier(args.Target);
    }

    // Same maths as the fork: the update interval is multiplied by (1 + Bonus) per active mutation.
    private void OnGetMultiplier(Entity<MutatableComponent> ent, ref GetMetabolicMultiplierEvent args)
    {
        foreach (var mutation in ent.Comp.Mutations.Values)
        {
            if (TryComp<MetabolismSpeedMutationComponent>(mutation, out var speed) && speed.Active)
                args.Multiply(1f + speed.Bonus);
        }
    }
}
