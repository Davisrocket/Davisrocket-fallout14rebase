// #Cythisiax Added - Which power armour frame a player spawns inside. Used by the server at spawn and by the lobby
// preview, so what players see is what they get.
using Content.Shared._ft14.Loadouts;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.LoadoutKit;

public static class LoadoutKitFrames
{
    /// <summary>The inventory slot a power armour frame stands in for on the Loadout sheet.</summary>
    public const string ArmorEquipSlot = "outerClothing";

    public static bool IsFrame(IPrototypeManager prototypes, IComponentFactory factory, string item)
    {
        return prototypes.TryIndex<EntityPrototype>(item, out var proto)
            && proto.TryComp<PowerArmorFrameComponent>(out _, factory);
    }

    /// <summary>
    /// The picked frame, or the job's default frame when no armour was picked at all. Any other armour pick wins over
    /// the default, and so does picking Nothing.
    /// </summary>
    public static string? FrameFor(IPrototypeManager prototypes, IComponentFactory factory, LoadoutKitPrototype kit,
        string job, IReadOnlyList<LoadoutKitPick> picks, HumanoidCharacterProfile? profile)
    {
        foreach (var pick in picks)
        {
            if (kit.TryGetSlot(pick.Slot, out var slot) && slot.EquipSlot == ArmorEquipSlot)
                return IsFrame(prototypes, factory, pick.Item) ? pick.Item : null;
        }

        if (!kit.DefaultFrames.TryGetValue(job, out var frame)
            || profile != null && PicksOuterClothing(prototypes, factory, profile, job))
            return null;

        return frame.Id;
    }

    // outer clothing from the normal loadout list, which is saved on the character instead of in the kit picks
    private static bool PicksOuterClothing(IPrototypeManager prototypes, IComponentFactory factory,
        HumanoidCharacterProfile profile, string job)
    {
        foreach (var pick in profile.RolePicks(job))
        {
            if (!prototypes.TryIndex<F14LoadoutGearPrototype>(pick.Prototype.Id, out var gear))
                continue;

            foreach (var id in gear.Items)
            {
                if (prototypes.TryIndex(id, out var item)
                    && item.TryComp<ClothingComponent>(out var clothing, factory)
                    && (clothing.Slots & SlotFlags.OUTERCLOTHING) != 0)
                    return true;
            }
        }

        return false;
    }
}
