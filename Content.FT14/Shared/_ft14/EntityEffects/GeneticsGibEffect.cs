// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - replaces the fork's GeneticsMedicalEffects/GeneticsLegacyEffects/GeneticsNestedEffects/
// GeneticsEffectPrototypes. Wizden already has ModifyStatusEffect, ModifyKnockdown, ModifyParalysis, Flammable,
// EyeDamage, SpawnEntity, PlaySound, Polymorph, Jitter, Electrocute, StaminaDamage, HealthChange, Emote, Ignite,
// PopupMessage, NestedEffect/NestedCondition, WhitelistCondition and the entityEffect/entityCondition prototypes;
// convert.py rewrites the fork YAML onto those. Gib is the one Wizden lacks as an effect.

using Content.Shared.EntityEffects;
using Content.Shared.Gibbing;

namespace Content.Shared._ft14.EntityEffects;

/// <summary>Gibs the target through Wizden's gibbing system.</summary>
public sealed partial class Gib : EntityEffectBase<Gib>
{
    /// <summary>Drop the giblets/contents instead of deleting them.</summary>
    [DataField] public bool DropGiblets = true;
}

public sealed partial class GibEffectSystem : EntityEffectSystem<TransformComponent, Gib>
{
    [Dependency] private GibbingSystem _gibbing = default!;

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<Gib> args)
    {
        _gibbing.Gib(ent, args.Effect.DropGiblets, args.User);
    }
}
