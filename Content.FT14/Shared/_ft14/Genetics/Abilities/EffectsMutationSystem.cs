// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.EntityEffects;
using Content.Shared._ft14.Genetics.Mutations;

namespace Content.Shared._ft14.Genetics.Abilities;

/// <summary>
/// Handles running effects for <see cref="EffectsMutationComponent"/>.
/// </summary>
public sealed partial class EffectsMutationSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!; // #Cythisiax Added - Wizden effects API

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EffectsMutationComponent, MutationAddedEvent>(OnAdded);
        SubscribeLocalEvent<EffectsMutationComponent, MutationRemovedEvent>(OnRemoved);
    }

    private void OnAdded(Entity<EffectsMutationComponent> ent, ref MutationAddedEvent args)
    {
        if (args.Automatic && ent.Comp.IgnoreAutomatic)
            return;

        Apply(args.Target, ent.Comp.Added);
    }

    private void OnRemoved(Entity<EffectsMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (args.Automatic && ent.Comp.IgnoreAutomatic)
            return;

        Apply(args.Target, ent.Comp.Removed);
    }

    private void Apply(EntityUid target, IEnumerable<EntityEffect> effects)
    {
        if (_net.IsClient)
            return;

        // #Cythisiax Edited - Wizden TryApplyEffect checks the effect's own conditions
        foreach (var effect in effects)
            _effects.TryApplyEffect(target, effect);
    }
}
