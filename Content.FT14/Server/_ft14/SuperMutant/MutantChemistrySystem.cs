// #Cythisiax Added - mutant rebalance, medicine, drugs and poison do a quarter less on mutants
// #Cythisiax Edited - ported to Wizden's stage metabolism: EE TryMetabolizeReagent and metabolism groups are gone,
// so this scales effect strength through ModifyMetabolismEffectScaleEvent (raised by MetabolizerSystem) and
// matches on the reagent's own group (Medicine, Toxins, Narcotics)
using Content.Shared._ft14.Metabolism;
using Content.Shared._ft14.SuperMutant;

namespace Content.Server._ft14.SuperMutant;

/// <summary>
/// Big mutant bodies shrug off part of every dose. Heals, buffs and poison all land weaker,
/// and timed effects run out sooner, but only once per dose so nothing gets cut twice.
/// </summary>
public sealed partial class MutantChemistrySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MutantPhysiologyComponent, ModifyMetabolismEffectScaleEvent>(OnModifyEffectScale);
    }

    private void OnModifyEffectScale(Entity<MutantPhysiologyComponent> ent, ref ModifyMetabolismEffectScaleEvent args)
    {
        if (!ent.Comp.ChemicalGroups.Contains(args.Reagent.Group))
            return;

        args.Scale *= ent.Comp.ChemicalMultiplier;
    }
}
