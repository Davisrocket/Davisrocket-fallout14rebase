using Content.Shared.Inventory;
using Content.Shared.Mobs;

namespace Content.Server._ft14.Brahdo;

/// <summary>
/// Handles <see cref="UnequipOnTriggerComponent"/> by unequipping each listed slot when the mob state changes.
/// </summary>
public sealed partial class UnequipOnTriggerSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<UnequipOnTriggerComponent, MobStateChangedEvent>(OnMobStateUnequip);
    }

    private void OnMobStateUnequip(Entity<UnequipOnTriggerComponent> ent, ref MobStateChangedEvent args)
    {
        if (!HasComp<InventoryComponent>(ent))
            return;

        foreach (var slot in ent.Comp.SlotsToUnequip)
        {
            _inventory.TryUnequip(ent,
                slot,
                silent: ent.Comp.IsSilent,
                force: ent.Comp.Forced,
                reparent: ent.Comp.DropToNearestParent,
                checkDoafter: ent.Comp.CheckForDoAfter);
        }
    }
}
