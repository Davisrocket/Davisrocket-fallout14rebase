// #Cythisiax Added - ported from Fallout14, Content.Server/_Misfits/EntityEffects/Effects/SpecialStatBoostEffect.cs
// EntityEffect that installs DrugSpecialBoostComponent on a player each metabolism tick while a
// SPECIAL-boosting drug is being metabolised. Each tick refreshes a timer so the boost persists
// for as long as the reagent remains in the bloodstream. Referenced from YAML as !type:SpecialStatBoostEffect.

using Content.Shared._ft14.SpecialStats;
using Content.Shared.EntityEffects;
using Content.Shared.Movement.Systems;
using Robust.Shared.Prototypes;

using Content.Shared._ft14.EntityEffects.Effects; // #Cythisiax Added - effect data class moved to Shared so the client can load reagents
namespace Content.Server._ft14.EntityEffects.Effects;


/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class SpecialStatBoostEffectSystem : EntityEffectSystem<MetaDataComponent, SpecialStatBoostEffect>
{
    [Dependency] private DrugSpecialBoostSystem _drugBoost = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<SpecialStatBoostEffect> args)
    {
        var effect = args.Effect;
        var uid = entity.Owner;
        var comp = EnsureComp<DrugSpecialBoostComponent>(uid);

        // Write each non-zero boost value. Direct assignment means the last drug to tick
        // (within the same frame) wins per stat, which is acceptable for current content.
        if (effect.StrengthBoost     != 0) comp.StrengthBoost     = effect.StrengthBoost;
        if (effect.PerceptionBoost   != 0) comp.PerceptionBoost   = effect.PerceptionBoost;
        if (effect.EnduranceBoost    != 0) comp.EnduranceBoost    = effect.EnduranceBoost;
        if (effect.CharismaBoost     != 0) comp.CharismaBoost     = effect.CharismaBoost;
        if (effect.AgilityBoost      != 0) comp.AgilityBoost      = effect.AgilityBoost;
        if (effect.IntelligenceBoost != 0) comp.IntelligenceBoost = effect.IntelligenceBoost;
        if (effect.LuckBoost         != 0) comp.LuckBoost         = effect.LuckBoost;

        // Push the expiry window forward. StatusLifetime is not scaled by reagent amount:
        // the boost is binary (active while the drug is present), not dose-proportional.
        _drugBoost.RefreshTimer(uid, comp, effect.StatusLifetime);

        // Agility changes walk/sprint speed, so recalc movement speed immediately.
        if (effect.AgilityBoost != 0)
            _movementSpeed.RefreshMovementSpeedModifiers(uid);

        Dirty(uid, comp);
    }
}
