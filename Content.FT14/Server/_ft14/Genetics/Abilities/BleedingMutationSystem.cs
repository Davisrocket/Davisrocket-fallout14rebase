// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared._ft14.Genetics.Mutations;
using Content.Shared.Body.Components; // #Cythisiax Added - Wizden namespace
using Content.Shared.Body.Systems; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Abilities;

public sealed partial class BleedingMutationSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<BleedingMutationComponent, MutationAddedEvent>(OnAdded);
        SubscribeLocalEvent<BleedingMutationComponent, MutationRemovedEvent>(OnRemoved);
    }

    private void OnAdded(Entity<BleedingMutationComponent> ent, ref MutationAddedEvent args)
    {
        if (!TryComp<BloodstreamComponent>(args.Target, out var blood))
            return;

        // #Cythisiax Edited - BloodstreamComponent is access-restricted in Wizden; go through the system
        _bloodstream.ChangeBloodRefreshAmount((args.Target, blood), blood.BloodRefreshAmount * ent.Comp.RefreshModifier);
        _bloodstream.SetBleedReductionAmount((args.Target, blood), blood.BleedReductionAmount / ent.Comp.BleedModifier);
    }

    private void OnRemoved(Entity<BleedingMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (!TryComp<BloodstreamComponent>(args.Target, out var blood))
            return;

        // #Cythisiax Edited - BloodstreamComponent is access-restricted in Wizden; go through the system
        _bloodstream.ChangeBloodRefreshAmount((args.Target, blood), blood.BloodRefreshAmount / ent.Comp.RefreshModifier);
        _bloodstream.SetBleedReductionAmount((args.Target, blood), blood.BleedReductionAmount * ent.Comp.BleedModifier);
    }
}
