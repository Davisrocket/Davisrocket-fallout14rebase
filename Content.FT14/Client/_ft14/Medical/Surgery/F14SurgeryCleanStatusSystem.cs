// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Client.Items;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Inventory;
using Robust.Shared.Containers;

namespace Content.Client._ft14.Medical.Surgery;

/// <summary>Puts the cleanliness bar in the hand panel of anything that has been used in surgery.</summary>
public sealed partial class F14SurgeryCleanStatusSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.ItemStatus<F14SurgeryDirtinessComponent>(ent =>
            new F14SurgeryDirtinessItemStatus(ent, EntityManager, _inventory, _container));
    }
}
