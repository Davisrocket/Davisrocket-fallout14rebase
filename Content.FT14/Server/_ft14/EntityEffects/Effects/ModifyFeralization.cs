// #Cythisiax Added - ported from Fallout14, Content.Server/_Misfits/EntityEffects/Effects/ModifyFeralization.cs

using Content.Server._ft14.Ghoul;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

using Content.Shared._ft14.EntityEffects.Effects; // #Cythisiax Added - effect data class moved to Shared so the client can load reagents
namespace Content.Server._ft14.EntityEffects.Effects;


/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class ModifyFeralizationEntityEffectSystem : EntityEffectSystem<FeralGhoulifyOverTimeComponent, ModifyFeralization>
{
    protected override void Effect(Entity<FeralGhoulifyOverTimeComponent> entity, ref EntityEffectEvent<ModifyFeralization> args)
    {
        var comp = entity.Comp;
        var minimum = args.Effect.MinimumThreshold;

        if (comp.CurrentFeral < minimum)
            return;

        comp.CurrentFeral += args.Effect.Delta;

        if (comp.CurrentFeral < minimum)
            comp.CurrentFeral = minimum;
    }
}
