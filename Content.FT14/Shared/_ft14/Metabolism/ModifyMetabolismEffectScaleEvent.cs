// #Cythisiax Added - lets fork systems (MutantChemistrySystem) weaken or strengthen reagent effects on Wizden's stage metabolism
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Metabolism;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Metabolism;

/// <summary>
/// Raised on the metabolizing body once per reagent per metabolism tick, before the reagent's effects run.
/// <see cref="Scale"/> multiplies the strength of every effect of that reagent for this tick. How much reagent
/// is used up is not changed.
/// </summary>
[ByRefEvent]
public record struct ModifyMetabolismEffectScaleEvent(ReagentPrototype Reagent, ProtoId<MetabolismStagePrototype> Stage, float Scale = 1f);
