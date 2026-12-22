// #Cythisiax Added - hands out or takes away the mutant body and abilities when someone's species changes mid round
// #Cythisiax Edited - ported to Wizden: listens on HumanoidProfileComponent for the fork SpeciesChangedEvent
// (raised from HumanoidProfileSystem.ApplyProfileTo) instead of EE's HumanoidAppearanceComponent
using Content.Shared._ft14.Humanoid;
using Content.Shared._ft14.SuperMutant;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.SuperMutant;

/// <summary>
/// The FEV serum turns people into super mutants and ghoul effects can turn mutants into something else,
/// both just swap the species in place. This makes sure the mutant melee, chem and gun handling and the three
/// abilities come along with the new species and go away with the old one.
/// </summary>
public sealed partial class MutantSpeciesSystem : EntitySystem
{
    private static readonly ProtoId<SpeciesPrototype> SuperMutantSpecies = "SuperMutant";
    private static readonly ProtoId<SpeciesPrototype> NightkinSpecies = "Nightkin";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HumanoidProfileComponent, SpeciesChangedEvent>(OnSpeciesChanged);
    }

    private void OnSpeciesChanged(Entity<HumanoidProfileComponent> ent, ref SpeciesChangedEvent args)
    {
        var wasMutant = IsMutant(args.OldSpecies);
        var isMutant = IsMutant(args.NewSpecies);

        if (!isMutant)
        {
            // no longer a mutant, so the mutant body and buttons go away and any running stance or charge ends with them
            if (wasMutant)
            {
                RemComp<MutantAbilitiesComponent>(ent.Owner);
                RemComp<MutantPhysiologyComponent>(ent.Owner);
            }

            return;
        }

        var physiology = EnsureComp<MutantPhysiologyComponent>(ent.Owner);

        // nightkin keep their own sharp aim, ordinary mutants get the wide first shot and slow spread growth
        if (args.NewSpecies == NightkinSpecies)
        {
            physiology.BaseSpreadMultiplier = 1f;
            physiology.SpreadGrowthMultiplier = 1f;
        }
        else
        {
            physiology.BaseSpreadMultiplier = 1.25f;
            physiology.SpreadGrowthMultiplier = 0.10f;
        }

        // adding it after spawn still runs its setup, so the three action buttons show up
        EnsureComp<MutantAbilitiesComponent>(ent.Owner);
    }

    private static bool IsMutant(ProtoId<SpeciesPrototype> species)
    {
        return species == SuperMutantSpecies || species == NightkinSpecies;
    }
}
