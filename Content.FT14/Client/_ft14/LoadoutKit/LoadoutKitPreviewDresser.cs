// #Cythisiax Added - Puts Loadout sheet picks onto a preview dummy, shared by the sheet and the lobby,
// character list and editor previews so they all show the same gear (issue 192).
using System.Linq;
using Content.Shared._ft14.LoadoutKit;
using Content.Shared.Inventory;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._ft14.LoadoutKit;

public static class LoadoutKitPreviewDresser
{
    private static readonly string[] WeaponPreviewSlots = { "suitstorage", "back" };

    // every picked piece of clothing swapped into its spot, then the primary on the suit storage or back when it
    // fits there. Power armour frames can't be worn and are left to ProfilePreviewSpriteView.ShowFrame.
    public static void Dress(IEntityManager entities, IPrototypeManager prototypes, EntityUid dummy,
        LoadoutKitPrototype layout, IReadOnlyList<LoadoutKitPick> picks)
    {
        var inventory = entities.System<InventorySystem>();
        if (!inventory.TryGetSlots(dummy, out var slots))
            return;

        foreach (var slot in layout.Slots)
        {
            if (slot.EquipSlot is not { } equipSlot || picks.FirstOrDefault(p => p.Slot == slot.Id) is not { } pick)
                continue;

            var empty = pick.Item == LoadoutKitPick.Empty;
            if (!empty && (!prototypes.HasIndex<EntityPrototype>(pick.Item)
                    || LoadoutKitFrames.IsFrame(prototypes, entities.ComponentFactory, pick.Item)))
                continue;

            // the belt, ID and pockets come off with the uniform, put them back on the new one like a spawn does
            var hanging = new List<(string Slot, EntityUid Item)>();
            foreach (var def in slots)
            {
                if (def.DependsOn == equipSlot && inventory.TryGetSlotEntity(dummy, def.Name, out var dependent))
                    hanging.Add((def.Name, dependent.Value));
            }

            if (inventory.TryUnequip(dummy, equipSlot, out var old, silent: true, force: true, reparent: false))
                entities.DeleteEntity(old.Value);

            if (!empty)
            {
                var spawned = entities.SpawnEntity(pick.Item, MapCoordinates.Nullspace);
                if (!inventory.TryEquip(dummy, spawned, equipSlot, silent: true, force: true))
                    entities.DeleteEntity(spawned);
            }

            foreach (var (hangingSlot, item) in hanging)
            {
                if (!inventory.TryEquip(dummy, item, hangingSlot, silent: true, force: true))
                    entities.DeleteEntity(item);
            }
        }

        if (layout.WeaponSlot(LoadoutKitWeapon.Primary) is { } primarySlot
            && picks.FirstOrDefault(p => p.Slot == primarySlot) is { } weapon
            && prototypes.HasIndex<EntityPrototype>(weapon.Item))
        {
            var spawned = entities.SpawnEntity(weapon.Item, MapCoordinates.Nullspace);
            var worn = false;
            foreach (var slot in WeaponPreviewSlots)
            {
                if (inventory.TryGetSlotEntity(dummy, slot, out _))
                    continue;

                if (inventory.TryEquip(dummy, spawned, slot, silent: true))
                {
                    worn = true;
                    break;
                }
            }

            if (!worn)
                entities.DeleteEntity(spawned);
        }
    }
}
