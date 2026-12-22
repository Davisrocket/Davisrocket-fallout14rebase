using System.Linq;
using Content.Server.Storage.Components;
using Content.Shared._ft14.Bunkers;
using Content.Shared._ft14.Genetics.Tools;
using Content.Shared._ft14.Weapons.Throwable;
using Content.Shared.Access.Components;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Ensnaring.Components;
using Content.Shared.Implants.Components;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Paper;
using Content.Shared.PDA;
using Content.Shared.Radio.Components;
using Content.Shared.Research.Components;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Content.Shared.Trigger.Components;
using Content.Shared.Trigger.Components.Effects;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Placement;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Bunkers;

public sealed partial class PersonalBunkerSystem
{
    [Dependency] private IPrototypeManager _bunkerProto = default!;
    [Dependency] private BotanySystem _botany = default!;
    [Dependency] private UseDelaySystem _bunkerUseDelay = default!; // #Cythisiax Added - clears saved cooldowns on loaded items (issue 201)

    private void InitializeBlacklist()
    {
        SubscribeLocalEvent<PlacementEntityEvent>(OnAdminPlaced);
    }

    // any item placed from the admin spawn menu is an event item as far as bunkers care. Furniture and walls
    // admins place aren't items, so fixing up someone's bunker still saves
    private void OnAdminPlaced(PlacementEntityEvent ev)
    {
        // #Cythisiax Edited - engine 299 sends every placed entity in one event (Entities) instead of one EditedEntity
        if (ev.PlacementEventAction != PlacementEventAction.Create)
            return;

        foreach (var change in ev.Entities)
        {
            if (HasComp<ItemComponent>(change.Entity))
                EnsureComp<BunkerNoSaveComponent>(change.Entity);
        }
    }

    // true for anything a bunker should never hold on to
    private bool BannedFromBunker(EntityUid uid)
    {
        if (HasComp<BunkerNoSaveComponent>(uid))
            return true;
        // ID cards and PDAs, plus any carried item that opens doors
        if (HasComp<IdCardComponent>(uid) || HasComp<PdaComponent>(uid)
            || (HasComp<AccessComponent>(uid) && HasComp<ItemComponent>(uid)))
            return true;
        // radio keys, headsets and anything else that holds radio keys
        if (HasComp<EncryptionKeyComponent>(uid) || HasComp<HeadsetComponent>(uid)
            || (HasComp<EncryptionKeyHolderComponent>(uid) && HasComp<ItemComponent>(uid)))
            return true;
        // grenades, bombs, molotovs and bolas you can carry. Explosive on its own is also on power cells and gas
        // tanks, so this goes by what arms or sets them off. Throwing knives and stars carry BunkerNoSave in their yaml
        if (HasComp<ItemComponent>(uid) && (HasComp<TimerTriggerComponent>(uid) || HasComp<ExplodeOnTriggerComponent>(uid)
            || HasComp<ImpactGrenadeComponent>(uid) || HasComp<EnsnaringComponent>(uid)))
            return true;
        // gene injectors keep their gene, so they could be printed in bulk and stored
        if (HasComp<MutatorComponent>(uid))
            return true;
        // #Cythisiax Added - pt3. loose bullets, magazines, ammo boxes and speed loaders. Guns keep their own
        // ammo part until they turn into displays, so those are left alone. Coconuts count as ammo too, so food is skipped
        if ((HasComp<CartridgeAmmoComponent>(uid) && !HasComp<EdibleComponent>(uid))
            || (HasComp<BallisticAmmoProviderComponent>(uid) && HasComp<ItemComponent>(uid) && !HasComp<GunComponent>(uid)))
            return true;
        // implanters for combat upgrades, crafting blueprints and stamps that could forge papers
        if (HasComp<ImplanterComponent>(uid) || HasComp<BlueprintComponent>(uid) || HasComp<StampComponent>(uid))
            return true;
        // sealed kits that open into weapons or armor, which would skip the display rule
        if (TryComp<SpawnItemsOnUseComponent>(uid, out var kit) && KitHoldsGear(kit))
            return true;
        return IsCombatMob(uid);
    }

    // #Cythisiax Added - pt3. how hard a living mob is. Pets like faction dogs, brahmin and cats stay, anything
    // past a dog's bite or health like deathclaws, yao guai, super mutants or gun robots is left out. Bodies still save
    private const float CombatMobBite = 20f;
    private const float CombatMobHealth = 150f;

    private bool IsCombatMob(EntityUid uid)
    {
        if (!TryComp<MobStateComponent>(uid, out var state) || state.CurrentState == MobState.Dead)
            return false;
        if (HasComp<GunComponent>(uid))
            return true;
        if (TryComp<MeleeWeaponComponent>(uid, out var bite) && bite.Damage.GetTotal() > CombatMobBite)
            return true;
        if (TryComp<MobThresholdsComponent>(uid, out var thresholds))
            foreach (var (health, at) in thresholds.Thresholds)
                if (at == MobState.Critical && health > CombatMobHealth)
                    return true;
        return false;
    }

    // which kit types hand out real weapons or armor, worked out once per kit
    private readonly Dictionary<string, bool> _kitHoldsGear = new();
    private static readonly string[] GearParts = { "Gun", "Armor", "PowerArmorIntegrity" };

    private bool KitHoldsGear(SpawnItemsOnUseComponent kit)
    {
        foreach (var entry in kit.Items)
        {
            if (entry.PrototypeId is not { } id)
                continue;
            if (!_kitHoldsGear.TryGetValue(id, out var gear))
            {
                gear = _bunkerProto.TryIndex<EntityPrototype>(id, out var proto)
                    && (GearParts.Any(proto.Components.ContainsKey)
                        || (proto.Components.ContainsKey("MeleeWeapon") && !proto.Components.ContainsKey("Tool")));
                _kitHoldsGear[id] = gear;
            }
            if (gear)
                return true;
        }
        return false;
    }

    private bool HasMutations(EntityUid plant) => TryComp<PlantComponent>(plant, out var data) && data.Mutations.Count > 0;

    // true if the thing or anything it sits inside is banned, so a headset in a backpack is left out too
    private bool BannedOrInsideBanned(EntityUid uid, EntityUid grid)
    {
        var current = uid;
        for (var depth = 0; depth < 128 && current.IsValid() && current != grid; depth++)
        {
            if (BannedFromBunker(current))
                return true;
            current = Transform(current).ParentUid;
        }
        return false;
    }

    // runs on everything a bunker just loaded. Wipes banned things older saves still have and
    // takes rolled mutations back off seeds, produce and trays
    private void ScrubLoaded(List<EntityUid> loaded)
    {
        var wiped = 0;
        foreach (var uid in loaded)
        {
            if (TerminatingOrDeleted(uid))
                continue;
            if (BannedFromBunker(uid))
            {
                QueueDel(uid);
                wiped++;
                continue;
            }
            // #Cythisiax Fixed - cooldowns are saved as times from the old round, which sit far in the future now, so
            // crates, briefcases and beakers stayed on cooldown and left click did nothing (issue 201)
            if (TryComp<UseDelayComponent>(uid, out var useDelay))
                _bunkerUseDelay.ResetAllDelays((uid, useDelay));
            // #Cythisiax Changed - Wizden keeps a seed's or produce's rolled plant on PlantData and a tray's changes
            // in MutationLevels, so the mutated bits are dropped here instead of swapping in a plain seed prototype
            // the components are write-restricted to Wizden's BotanySystem, which resets them for us
            if (TryComp<SeedComponent>(uid, out var seed) && seed.PlantData is { } seedData && HasMutations(seedData)
                || TryComp<ProduceComponent>(uid, out var produce) && produce.PlantData is { } produceData && HasMutations(produceData))
            {
                _botany.ResetPlantSnapshot(uid);
            }
            if (TryComp<PlantHolderComponent>(uid, out var tray) && tray.MutationLevels.Count > 0)
            {
                tray.MutationLevels.Clear();
                tray.MutationMod = 1f;
                Dirty(uid, tray);
            }
        }
        if (wiped > 0)
            Log.Info($"Removed {wiped} banned items from a loaded bunker.");
    }
}
