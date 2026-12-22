// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.EntityEffects;
using Content.Shared._ft14.Common.Movement;
using Content.Shared._ft14.Genetics.Mutations;

namespace Content.Shared._ft14.Genetics.Abilities;

public sealed partial class MutationTriggerSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!; // #Cythisiax Added - Wizden effects API

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TriggerOnWalkComponent, FootStepEvent>(OnWalk);
    }

    private void OnWalk(Entity<TriggerOnWalkComponent> ent, ref FootStepEvent args) => Apply(ent.Owner);

    public void Apply(EntityUid mutation)
    {
        if (_net.IsClient || !TryComp<EffectOnTriggerMutationComponent>(mutation, out var effects) ||
            CompOrNull<MutationComponent>(mutation)?.Target is null)
            return;

        // #Cythisiax Edited - Wizden TryApplyEffect checks the effect's own conditions
        foreach (var effect in effects.Effects)
            _effects.TryApplyEffect(mutation, effect);
    }
}
