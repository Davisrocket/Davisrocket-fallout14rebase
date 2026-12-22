// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared._ft14.Genetics.Mutations;
using Content.Shared.Temperature.Components; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Abilities;

public sealed partial class TemperatureDamageMutationSystem : EntitySystem
{
    public override void Initialize()
    {
        SubscribeLocalEvent<TemperatureDamageMutationComponent, MutationAddedEvent>(OnAdded);
        SubscribeLocalEvent<TemperatureDamageMutationComponent, MutationRemovedEvent>(OnRemoved);
    }

    // #Cythisiax Edited - Wizden keeps damage thresholds on TemperatureDamageComponent
    private void OnAdded(Entity<TemperatureDamageMutationComponent> ent, ref MutationAddedEvent args)
    {
        if (!TryComp<TemperatureDamageComponent>(args.Target, out var comp))
            return;
        comp.ColdDamageThreshold += ent.Comp.ColdOffset;
        comp.HeatDamageThreshold += ent.Comp.HeatOffset;
        Dirty(args.Target, comp);
    }

    private void OnRemoved(Entity<TemperatureDamageMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (!TryComp<TemperatureDamageComponent>(args.Target, out var comp))
            return;
        comp.ColdDamageThreshold -= ent.Comp.ColdOffset;
        comp.HeatDamageThreshold -= ent.Comp.HeatOffset;
        Dirty(args.Target, comp);
    }
}
