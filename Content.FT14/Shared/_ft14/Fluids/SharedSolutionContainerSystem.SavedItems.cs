// #Cythisiax Added - hooks the liquids of items from player saves back up. A saved item never gets MapInit a second time,
// and that is where Wizden moves old solutions over and fills the list items find their solutions with.
using System.Linq;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Robust.Shared.Containers;

namespace Content.Shared.Chemistry.EntitySystems;

public abstract partial class SharedSolutionContainerSystem
{
    /// <summary>
    /// Makes the solutions of an item that was just loaded from a save usable again. Safe to call on any entity.
    /// </summary>
    public void RestoreSavedSolutions(EntityUid uid)
    {
        if (SolutionManagerQuery.TryComp(uid, out var manager))
        {
            var container = ContainerSystem.EnsureContainer<Container>(uid, manager.Container);
            foreach (var contained in container.ContainedEntities)
            {
                if (!SolutionQuery.TryComp(contained, out var solution))
                    continue;

                EnsureComp<ContainedSolutionComponent>(contained, out var link);
                link.Container = uid;
                manager.Solutions[solution.Id] = (contained, solution);
            }

            // saved by the old server: the item has none yet, so it gets its own before the saved amounts go in
            if (manager.Solutions.Count == 0)
                InitializeManager((uid, manager));

            manager.SolutionEnts = null;
        }

#pragma warning disable CS0612, CS0618 // the old component is the whole point here
        if (TryComp<SolutionContainerManagerComponent>(uid, out var old))
            PortOldSolutions((uid, old));
#pragma warning restore CS0612, CS0618

        // sprites and fill levels follow the amounts; nothing reacts, these chems were already settled when saved
        foreach (var (_, solution) in EnumerateSolutions(uid).ToArray())
            UpdateChemicals(solution, false);
    }
}
