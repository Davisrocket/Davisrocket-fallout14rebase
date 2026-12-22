// #Cythisiax Added - job special that swaps the envirohelm power cell (EE ModifyEnvirohelmSpecial), ported onto
// Wizden's ItemSlots, Inventory and Tag systems.
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Roles;
using Content.Shared.Tag;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Server.Jobs;

[UsedImplicitly]
public sealed partial class ModifyEnvirohelmSpecial : JobSpecial
{
    /// <summary>
    /// The new power cell of the envirohelm.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<EntityPrototype> PowerCell { get; private set; }

    // #Cythisiax Edited - plain id: the Plasmaman species is held pending (Tools/f14port/hold.txt), and a ProtoId
    // field fails prototype validation while it is absent; the special just does nothing until it is ported.
    private const string Species = "Plasmaman";

    private static readonly ProtoId<TagPrototype> Tag = "Envirohelm";

    private const string Slot = "head";

    private const string ItemSlot = "cell_slot";

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        if (!entMan.TryGetComponent<HumanoidProfileComponent>(mob, out var profileComp) ||
            profileComp.Species.Id != Species ||
            !entMan.System<InventorySystem>().TryGetSlotEntity(mob, Slot, out var helmet) ||
            helmet is not { } envirohelm ||
            !entMan.System<TagSystem>().HasTag(envirohelm, Tag) ||
            !entMan.TryGetComponent<ItemSlotsComponent>(envirohelm, out var itemSlotsComp))
            return;

        var itemSlotsSystem = entMan.System<ItemSlotsSystem>();

        if (itemSlotsSystem.GetItemOrNull((envirohelm, itemSlotsComp), ItemSlot) is { } powerCellToDelete)
            entMan.DeleteEntity(powerCellToDelete);

        var powerCell = entMan.Spawn(PowerCell);

        if (!itemSlotsSystem.TryInsert((envirohelm, itemSlotsComp), ItemSlot, powerCell, null, excludeUserAudio: true))
            entMan.DeleteEntity(powerCell);
    }
}
