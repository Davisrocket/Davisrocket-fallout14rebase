// #Cythisiax Added - How a fork loadout item finds its slot (shared, so the lobby preview dresses the same way the
// server does at spawn). Like the fork's EE loadouts: the first inventory slot the clothing fits is the one it goes in;
// an exclusive pick replaces what is there, but only when the new piece really goes on.
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;

namespace Content.Shared._ft14.Loadouts;

public sealed partial class F14LoadoutWearSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;

    /// <summary>Puts the item on, or returns false and leaves it where it is.</summary>
    public bool TryWear(EntityUid mob, EntityUid item, bool exclusive)
    {
        if (!TryComp<ClothingComponent>(item, out var clothing) || !_inventory.TryGetSlots(mob, out var slots))
            return false;

        // #Cythisiax Added - a second weapon looks for another free spot (belt, back) instead of giving up when the first
        // one it fits is taken by the first weapon
        if (!exclusive && (HasComp<MeleeWeaponComponent>(item) || HasComp<GunComponent>(item)))
            return TryHang(mob, item, clothing);

        foreach (var slot in slots)
        {
            if (!clothing.Slots.HasFlag(slot.SlotFlags))
                continue;

            if (!_inventory.TryGetSlotEntity(mob, slot.Name, out var old))
                return _inventory.TryEquip(mob, item, slot.Name, silent: true, force: true);

            if (!exclusive)
                return false;

            // take the old piece off, and only throw it away when the new one really goes on
            if (!_inventory.TryUnequip(mob, slot.Name, out var removed, silent: true, force: true))
                return false;

            if (_inventory.TryEquip(mob, item, slot.Name, silent: true, force: true))
            {
                PredictedQueueDel(removed ?? old);
                return true;
            }

            if (removed != null)
                _inventory.TryEquip(mob, removed.Value, slot.Name, silent: true, force: true);
            return false;
        }

        return false;
    }

    // #Cythisiax Added - any free slot the weapon can really go in, else the first one it fits by force like other gear
    private bool TryHang(EntityUid mob, EntityUid item, ClothingComponent clothing)
    {
        if (!_inventory.TryGetSlots(mob, out var slots))
            return false;

        string? first = null;
        foreach (var slot in slots)
        {
            if (!clothing.Slots.HasFlag(slot.SlotFlags))
                continue;

            first ??= slot.Name;
            if (!_inventory.TryGetSlotEntity(mob, slot.Name, out _)
                && _inventory.TryEquip(mob, item, slot.Name, silent: true))
                return true;
        }

        return first != null
            && !_inventory.TryGetSlotEntity(mob, first, out _)
            && _inventory.TryEquip(mob, item, first, silent: true, force: true);
    }
}
