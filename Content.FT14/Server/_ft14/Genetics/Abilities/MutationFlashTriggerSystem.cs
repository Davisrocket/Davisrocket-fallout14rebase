// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Flash;
using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared._ft14.Genetics.Mutations;
using Robust.Shared.Random;
using Content.Shared.Flash; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Abilities;

public sealed partial class MutationFlashTriggerSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MutationTriggerSystem _triggers = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MutatableComponent, AfterFlashedEvent>(OnFlashed);
    }

    private void OnFlashed(Entity<MutatableComponent> ent, ref AfterFlashedEvent args)
    {
        foreach (var mutation in ent.Comp.Mutations.Values)
        {
            if (TryComp<TriggerOnFlashedComponent>(mutation, out var trigger) && _random.Prob(trigger.Prob))
                _triggers.Apply(mutation);
        }
    }

}
