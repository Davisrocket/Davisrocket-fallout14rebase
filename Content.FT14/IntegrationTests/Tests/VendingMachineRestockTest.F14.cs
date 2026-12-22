// #Cythisiax Added - requisitions restocks, moved out of Wizden's VendingMachineRestockTest.cs unchanged
#nullable enable
using System.Collections.Generic;
using Content.Shared.Containers;
using Content.Shared.VendingMachines.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests;

public sealed partial class VendingMachineRestockTest
{
    private void RemoveRequisitionsRestocks(HashSet<EntProtoId<VendingMachineRestockComponent>> restockEntities,
        Dictionary<EntProtoId<EntityTableContainerFillComponent>,
            List<EntProtoId<VendingMachineRestockComponent>>> entitiesWhichSpawnRestocks)
    {
        // #Cythisiax Added - Fallout14 factions buy crates through their requisitions computers, not cargo products
        foreach (var proto in SProtoMan.EnumeratePrototypes<EntityPrototype>())
        {
            if (!proto.TryGetComponent<Content.Shared._ft14.Requisitions.Components.RequisitionsComputerComponent>(out var reqs, SEntMan.ComponentFactory))
                continue;

            foreach (var category in reqs.Categories)
            {
                foreach (var entry in category.Entries)
                {
                    restockEntities.Remove(entry.Crate.Id);
                    if (!entitiesWhichSpawnRestocks.Remove(entry.Crate.Id, out var spawned))
                        continue;

                    foreach (var restock in spawned)
                        restockEntities.Remove(restock);
                }
            }
        }
    }
}
