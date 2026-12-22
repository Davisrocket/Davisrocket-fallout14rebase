// #Cythisiax Added - fork `solution:` regeneration, moved out of Wizden's SolutionRegenerationSystem.cs unchanged
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.FixedPoint;

namespace Content.Shared.Chemistry.EntitySystems;

public sealed partial class SolutionRegenerationSystem
{
    private void UpdateNamedSolutions()
    {
        // #Cythisiax Added - regeneration that names a solution of its owner (fork `solution:`)
        var named = EntityQueryEnumerator<SolutionRegenerationComponent, SolutionManagerComponent>();
        while (named.MoveNext(out var uid, out var regen, out var manager))
        {
            if (regen.SolutionName == null || HasComp<SolutionComponent>(uid) || _timing.CurTime < regen.NextRegenTime)
                continue;

            regen.NextRegenTime += regen.Duration;
            Dirty(uid, regen);
            if (!_solutionContainer.TryGetSolution((uid, manager), regen.SolutionName, out var soln))
                continue;

            var amount = FixedPoint2.Min(soln.Value.Comp.Solution.AvailableVolume, regen.Generated.Volume);
            if (amount <= FixedPoint2.Zero)
                continue;

            var generated = amount == regen.Generated.Volume
                ? regen.Generated
                : regen.Generated.Clone().SplitSolution(amount);
            _solutionContainer.TryAddSolution(soln.Value, generated);
        }
    }
}
