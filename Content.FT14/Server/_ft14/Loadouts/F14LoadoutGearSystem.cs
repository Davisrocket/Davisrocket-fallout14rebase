// #Cythisiax Added - Puts on the gear of the fork's loadout picks when a player spawns (see F14LoadoutGearPrototype).
// Same rules as the fork's EE loadout system: each item is worn in the first inventory slot its clothing fits;
// an exclusive pick replaces what the role wears there (only when the new piece really fits); anything that
// can't be worn goes into the back, suit-storage or belt storage, then a hand, else it stays at their feet.
// Runs after Wizden has put on the job's starting gear and role loadout.
using System.Linq;
using Content.Server._ft14.LoadoutKit;
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared._ft14.C27;
using Content.Shared._ft14.Loadouts;
using Content.Shared._ft14.Paint;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Loadouts;

public sealed partial class F14LoadoutGearSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private F14LoadoutWearSystem _wear = default!;
    [Dependency] private LoadoutKitSystem _loadoutKit = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private MetaDataSystem _metaData = default!;

    // fork order: backpacks first, then hardsuit storage, then belts
    private static readonly string[] FallbackStorageSlots = { "back", "suitstorage", "belt" };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawn);
    }

    private void OnPlayerSpawn(PlayerSpawnCompleteEvent ev)
    {
        if (ev.JobId == null)
            return;

        // #Cythisiax Added - the fork's JobPrototype.spawnLoadout: false (robots, synths, followers) means no loadout gear
        if (_prototypes.TryIndex<JobPrototype>(ev.JobId, out var job) && !job.SpawnLoadout)
            return;

        var roleId = LoadoutSystem.GetJobPrototype(ev.JobId);
        if (!_prototypes.TryIndex<RoleLoadoutPrototype>(roleId, out var roleProto))
            return;

        // #Cythisiax Fixed - robot slot roles offer C-27 gear only; protectrons, handies and the like get none (issue 216)
        if (roleProto.F14LoadoutSpecies != null && !HasComp<MisfitsC27Component>(ev.Mob))
            return;

        // #Cythisiax Fixed - other robot bodies (Mr Gutsy, Eyebot) get no clothing on any role, only C-27s wear the sheet
        if (HasComp<BorgChassisComponent>(ev.Mob) && !HasComp<MisfitsC27Component>(ev.Mob))
            return;

        // #Cythisiax Fixed - a role whose Loadout was never saved got no gear at all, not even the defaults its groups
        // require (C-27 plating and helmet). Fill in the same defaults Wizden uses at spawn.
        if (!ev.Profile.Loadouts.TryGetValue(roleId, out var roleLoadout))
        {
            roleLoadout = new RoleLoadout(roleId);
            roleLoadout.SetDefault(ev.Profile, ev.Player, _prototypes);
        }

        foreach (var group in roleLoadout.SelectedLoadouts.OrderBy(g => roleProto.Groups.FindIndex(e => e == g.Key)))
        {
            foreach (var pick in group.Value)
            {
                if (_prototypes.TryIndex<F14LoadoutGearPrototype>(pick.Prototype.Id, out var gear))
                    Apply(ev.Mob, gear, job?.StartingGear, pick);
            }
        }
    }

    public void Apply(EntityUid mob, F14LoadoutGearPrototype gear, ProtoId<StartingGearPrototype>? jobGear = null, Loadout? pick = null)
    {
        var coords = Transform(mob).Coordinates;
        foreach (var proto in gear.Items)
        {
            var item = Spawn(proto, coords);
            if (pick != null)
                Customize(item, gear, pick);

            // #Cythisiax Fixed - a picked uniform or backpack taking over a worn one: the ID, pockets and bag contents move
            // over with it. TryWear just deletes the old piece, which left the ID on the floor and lost what was in the bag
            if (gear.Exclusive && TakesWornSpot(mob, item) && _loadoutKit.WearInstead(mob, item))
            {
                RunFunctions(mob, item, gear, null);
                continue;
            }

            if (_wear.TryWear(mob, item, gear.Exclusive))
            {
                RunFunctions(mob, item, gear, jobGear);
                continue;
            }

            // #Cythisiax Added - like the fork: clothing picked for this role is worn in place of the role's own piece
            // (its contents move over, rank pins stay) instead of going in the bag because the spot was taken
            if (HasComp<ClothingComponent>(item) && _loadoutKit.WearInstead(mob, item))
            {
                RunFunctions(mob, item, gear, null);
                continue;
            }

            if (!TryStash(mob, item))
                _hands.TryPickupAnyHand(mob, item, checkActionBlocker: false, animate: false);

            RunFunctions(mob, item, gear, null);
        }
    }

    // #Cythisiax Added - the player's own name, description and tint from the Loadout sheet (issue 89). The tint
    // is the same paint the spray cans use.
    private void Customize(EntityUid item, F14LoadoutGearPrototype gear, Loadout pick)
    {
        if (gear.CustomName && !string.IsNullOrWhiteSpace(pick.CustomName))
            _metaData.SetEntityName(item, pick.CustomName);

        if (gear.CustomDescription && !string.IsNullOrWhiteSpace(pick.CustomDescription))
            _metaData.SetEntityDescription(item, pick.CustomDescription);

        if (!F14LoadoutCustomization.TryGetTint(gear, pick, out var color))
            return;

        EnsureComp<AppearanceComponent>(item);
        var paint = EnsureComp<PaintedObjectComponent>(item);
        paint.Color = color;
        paint.Enabled = true;
        Dirty(item, paint);
    }

    // #Cythisiax Added - true when the first spot this fits, the one TryWear goes for, already has something in it
    private bool TakesWornSpot(EntityUid mob, EntityUid item)
    {
        if (!TryComp<ClothingComponent>(item, out var clothing) || !_inventory.TryGetSlots(mob, out var slots))
            return false;

        foreach (var slot in slots)
        {
            if (clothing.Slots.HasFlag(slot.SlotFlags))
                return _inventory.TryGetSlotEntity(mob, slot.Name, out _);
        }

        return false;
    }

    // #Cythisiax Added - the fork's loadout functions, run for each item once it is placed
    private void RunFunctions(EntityUid mob, EntityUid item, F14LoadoutGearPrototype gear, ProtoId<StartingGearPrototype>? jobGear)
    {
        foreach (var function in gear.Functions)
        {
            switch (function)
            {
                case F14LoadoutFiledStorage:
                    FileStorage(mob, item, jobGear);
                    break;
                case F14LoadoutMakeFollower:
                    MakeFollower(mob, item);
                    break;
                case F14LoadoutDeleteHelmet:
                    DeleteHelmet(mob);
                    break;
            }
        }
    }

    // The new bag gets what the role's starting gear keeps in its back storage (fork InsertBack). Only for a bag
    // worn on the back; a bag that took over a worn piece already got that piece's contents.
    private void FileStorage(EntityUid mob, EntityUid bag, ProtoId<StartingGearPrototype>? jobGear)
    {
        if (jobGear == null
            || !_prototypes.TryIndex(jobGear.Value, out var startingGear)
            || !startingGear.Storage.TryGetValue("back", out var protos)
            || !_inventory.TryGetSlotEntity(mob, "back", out var worn)
            || worn != bag
            || !TryComp<StorageComponent>(bag, out var storage))
            return;

        var coords = Transform(mob).Coordinates;
        foreach (var proto in protos)
        {
            var filed = Spawn(proto, coords);
            if (!_storage.Insert(bag, filed, out _, storageComp: storage, playSound: false))
                QueueDel(filed);
        }
    }

    private void MakeFollower(EntityUid mob, EntityUid follower)
    {
        if (!TryComp<HTNComponent>(follower, out var htn))
            return;

        _npc.SetBlackboard(follower, NPCBlackboard.FollowTarget, new EntityCoordinates(mob, System.Numerics.Vector2.Zero), htn);
        _htn.Replan(htn);
    }

    private void DeleteHelmet(EntityUid mob)
    {
        if (_inventory.TryGetSlotEntity(mob, "head", out var helmet))
            QueueDel(helmet);
    }

    private bool TryStash(EntityUid mob, EntityUid item)
    {
        if (!TryComp<ItemComponent>(item, out var itemComp))
            return false;

        foreach (var slotName in FallbackStorageSlots)
        {
            if (!_inventory.TryGetSlotEntity(mob, slotName, out var holder)
                || !TryComp<StorageComponent>(holder, out var storage)
                || !_storage.CanInsert(holder.Value, item, out _, storage, itemComp))
                continue;

            if (_storage.Insert(holder.Value, item, out _, storageComp: storage, playSound: false))
                return true;
        }

        return false;
    }
}
