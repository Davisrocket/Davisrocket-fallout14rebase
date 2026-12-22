// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions.Events;
using Content.Shared.EntityEffects;

namespace Content.Shared._ft14.Actions;

public sealed partial class EffectActionSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!; // #Cythisiax Added - Wizden effects API

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<EffectActionComponent, ActionPerformedEvent>(OnPerformed);
        SubscribeLocalEvent<EffectActionComponent, EffectInstantActionEvent>(OnInstant);
        SubscribeLocalEvent<EffectActionComponent, EffectTargetActionEvent>(OnTarget);
    }

    private void OnPerformed(Entity<EffectActionComponent> ent, ref ActionPerformedEvent args)
    {
        if (ent.Comp.OnPerformed)
            Apply(args.Performer, ent.Comp.Effects);
    }

    private void OnInstant(Entity<EffectActionComponent> ent, ref EffectInstantActionEvent args)
    {
        Apply(args.Performer, ent.Comp.Effects);
        args.Handled = true;
    }

    private void OnTarget(Entity<EffectActionComponent> ent, ref EffectTargetActionEvent args)
    {
        Apply(args.Target, ent.Comp.Effects);
        args.Handled = true;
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
