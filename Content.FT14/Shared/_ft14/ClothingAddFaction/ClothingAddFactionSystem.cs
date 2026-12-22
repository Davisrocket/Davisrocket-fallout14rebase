// #Cythisiax Added - ported from fork Content.Shared/Nyanotrasen/NPC/Systems/FactionSystem.Items.cs
// Ported as a standalone system instead of a partial of NpcFactionSystem, so Wizden's NpcFactionSystem.Initialize is not touched.
using Content.Shared._ft14.NPC.Components.Faction;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory.Events;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.NPC.Systems;

/// <summary>
/// Adds the faction from <see cref="ClothingAddFactionComponent"/> to the wearer while the clothing is equipped.
/// </summary>
public sealed partial class ClothingAddFactionSystem : EntitySystem
{
    [Dependency] private NpcFactionSystem _npcFaction = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ClothingAddFactionComponent, GotEquippedEvent>(OnClothingEquipped);
        SubscribeLocalEvent<ClothingAddFactionComponent, GotUnequippedEvent>(OnClothingUnequipped);
    }

    private void OnClothingEquipped(EntityUid uid, ClothingAddFactionComponent component, GotEquippedEvent args)
    {
        if (!TryComp<ClothingComponent>(uid, out var clothing))
            return;

        if (!clothing.Slots.HasFlag(args.SlotFlags))
            return;

        if (!TryComp<NpcFactionMemberComponent>(args.EquipTarget, out var factionComponent))
            return;

        if (_npcFaction.IsMember((args.EquipTarget, factionComponent), component.Faction))
            return;

        component.IsActive = true;
        _npcFaction.AddFaction(args.EquipTarget, component.Faction);
    }

    private void OnClothingUnequipped(EntityUid uid, ClothingAddFactionComponent component, GotUnequippedEvent args)
    {
        if (!component.IsActive)
            return;

        component.IsActive = false;

        // #Cythisiax Fixed - the job's faction is applied after the ID is put on, so taking the ID off removed it
        // and left the player with no faction (issue 151)
        if (IsOwnFaction(args.EquipTarget, component.Faction))
            return;

        _npcFaction.RemoveFaction(args.EquipTarget, component.Faction);
    }

    // #Cythisiax Added - whether the wearer has this faction without any clothing, from their job or species (issue 151)
    private bool IsOwnFaction(EntityUid wearer, ProtoId<NpcFactionPrototype> faction)
    {
        if (TryComp<F14OwnFactionsComponent>(wearer, out var own) && own.Factions.Contains(faction))
            return true;

        if (MetaData(wearer).EntityPrototype is not { } prototype
            || !prototype.TryComp<NpcFactionMemberComponent>(out var species, Factory))
            return false;

        var factions = species.Factions; // RA0002: read into a local, then call
        return factions.Contains(faction);
    }
}
