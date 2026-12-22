using System.Linq;
using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Examine;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Chemistry;

/// <summary>
/// Characters with maximum Intelligence can read the reagents of any solution (containers and mobs) when examining it.
/// Ported from the fork's ChemistTraitSystem onto Wizden's SolutionManagerComponent (solutions are entities now).
/// </summary>
public sealed partial class ChemistTraitSystem : EntitySystem
{
    private const int IntelligenceChemExamineThreshold = 10;

    [Dependency] private SharedSolutionContainerSystem _solutionSystem = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SolutionManagerComponent, ExaminedEvent>(OnExamineSolutionContainer);
        SubscribeLocalEvent<SolutionComponent, ExaminedEvent>(OnExamineSolution);
    }

    private void OnExamineSolutionContainer(Entity<SolutionManagerComponent> entity, ref ExaminedEvent args)
    {
        PushReagents((entity.Owner, entity.Comp), ref args);
    }

    // #Cythisiax Fixed - food, pills, syringes and anything else with one liquid has it on the item itself, without a
    // SolutionManagerComponent, so max Intelligence never read them
    private void OnExamineSolution(Entity<SolutionComponent> entity, ref ExaminedEvent args)
    {
        // the handler above already lists this one too
        if (!HasComp<SolutionManagerComponent>(entity))
            PushReagents((entity.Owner, null), ref args);
    }

    private void PushReagents(Entity<SolutionManagerComponent?> entity, ref ExaminedEvent args)
    {
        if (_special.GetEffective(args.Examiner, SpecialStat.Intelligence) < IntelligenceChemExamineThreshold)
            return;

        var reagentLines = new List<string>();
        foreach (var (_, solutionEntity) in _solutionSystem.EnumerateSolutions(entity))
        {
            var solution = solutionEntity.Comp.Solution;
            if (solution.Volume <= 0)
                continue;

            var sorted = solution.GetReagentPrototypes(_prototype)
                .OrderByDescending(pair => pair.Value.Value)
                .ThenBy(pair => pair.Key.LocalizedName);

            foreach (var (proto, quantity) in sorted)
            {
                reagentLines.Add(Loc.GetString("scannable-solution-chemical",
                    ("type", proto.LocalizedName),
                    ("color", proto.SubstanceColor.ToHexNoAlpha()),
                    ("amount", quantity)));
            }
        }

        if (reagentLines.Count == 0)
            return;

        using (args.PushGroup(nameof(ChemistTraitSystem)))
        {
            args.PushMarkup(Loc.GetString("scannable-solution-main-text"));
            foreach (var line in reagentLines)
                args.PushMarkup(line);
        }
    }
}
