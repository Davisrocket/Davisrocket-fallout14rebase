// #Cythisiax Added - the Loadout sheet lists and the pocket kits: every job on a list has something to pick, every
// pick spawns and goes where the sheet says, every gun on a list comes with ammo that fits, and every pocket kit
// hands out a box that opens. The kit boxes were left out of the port once, so the kits vanished and gave nothing.
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ft14.LoadoutKit;
using Content.Server.Storage.Components;
using Content.Server._ft14.UndecidedLoadout.Components;
using Content.Shared._ft14.LoadoutKit;
using Content.Shared._ft14.UndecidedLoadout;
using Content.Shared.Clothing.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Power.Components;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14LoadoutKitTest : GameTest
{
    private static readonly EntProtoId Human = "MobHuman";
    private static readonly EntProtoId RifleKit = "NCRtrooperloadoutkits";

    // the lists that have to cover every job of their faction that gets loadout gear
    private static readonly string[] FullDepartments =
    {
        "Townsfolk",
        "Tribe",
        "Eighties",
        "NewCanaan",
        "Vault",
    };

    public override PoolSettings PoolSettings => new() { Dirty = true };

    [Test]
    public async Task EveryListedJobHasPicks()
    {
        var server = Pair.Server;
        var protos = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var problems = new List<string>();
            var listed = new Dictionary<string, string>();
            foreach (var kit in protos.EnumeratePrototypes<LoadoutKitPrototype>())
            {
                foreach (var job in kit.JobTiers.Keys)
                {
                    if (!protos.HasIndex(job))
                        problems.Add($"{kit.ID}: job {job} does not exist");
                    else if (!listed.TryAdd(job, kit.ID))
                        problems.Add($"{job} is on two lists, {listed[job]} and {kit.ID}");

                    if (kit.Slots.Sum(s => kit.EntriesFor(job, s.Id).Count) == 0)
                        problems.Add($"{kit.ID}: {job} has nothing to pick");

                    // the lobby skips its "never picked a loadout" warning for a job without a role loadout
                    if (!protos.HasIndex<RoleLoadoutPrototype>(F14RoleLoadoutExtensions.RoleIdFor(job)))
                        problems.Add($"{kit.ID}: {job} has no role loadout");
                }

                foreach (var entry in kit.Sections.SelectMany(s => s.Entries))
                {
                    if (!protos.HasIndex(entry.Id))
                        problems.Add($"{kit.ID}: {entry.Id} does not exist");
                    if (!kit.TryGetSlot(entry.Slot, out _))
                        problems.Add($"{kit.ID}: {entry.Id} is in slot {entry.Slot}, which the list does not have");
                }
            }

            foreach (var departmentId in FullDepartments)
            {
                if (!protos.TryIndex<DepartmentPrototype>(departmentId, out var department))
                {
                    problems.Add($"department {departmentId} does not exist");
                    continue;
                }

                foreach (var role in department.Roles)
                {
                    if (protos.TryIndex(role, out var job) && job is { SetPreference: true, SpawnLoadout: true }
                        && !listed.ContainsKey(job.ID))
                        problems.Add($"{departmentId}: {job.ID} has no Loadout list");
                }
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        });
    }

    [Test]
    public async Task ListedGearSpawnsAndFits()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var inventory = entMan.System<InventorySystem>();
            var human = entMan.SpawnEntity(Human, map.GridCoords);
            var problems = new List<string>();
            var spawned = new HashSet<string>();

            foreach (var kit in protos.EnumeratePrototypes<LoadoutKitPrototype>())
            {
                foreach (var entry in kit.Sections.SelectMany(s => s.Entries))
                {
                    if (spawned.Add(entry.Id))
                    {
                        Assert.DoesNotThrow(() => entMan.DeleteEntity(entMan.SpawnEntity(entry.Id, map.GridCoords)),
                            $"{kit.ID}: {entry.Id} failed to spawn");
                    }

                    if (!kit.TryGetSlot(entry.Slot, out var slot) || slot.EquipSlot is not { } equipSlot
                        || LoadoutKitFrames.IsFrame(protos, entMan.ComponentFactory, entry.Id)
                        || !inventory.TryGetSlot(human, equipSlot, out var definition))
                        continue;

                    if (!protos.Index(entry.Id).TryComp<ClothingComponent>(out var clothing, entMan.ComponentFactory)
                        || (clothing.Slots & definition.SlotFlags) == 0)
                        problems.Add($"{kit.ID}: {entry.Id} can't be worn in {equipSlot}");
                }
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        });
    }

    [Test]
    public async Task ListedGunsComeWithAmmo()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var system = entMan.System<LoadoutKitSystem>();
            var factory = entMan.ComponentFactory;
            var problems = new HashSet<string>();
            var guns = 0;

            foreach (var kit in protos.EnumeratePrototypes<LoadoutKitPrototype>())
            {
                foreach (var job in kit.JobTiers.Keys)
                {
                    foreach (var slot in kit.Slots.Where(s => s.Weapon != LoadoutKitWeapon.None))
                    {
                        foreach (var entry in kit.EntriesFor(job, slot.Id))
                        {
                            // guns that charge themselves need no spares
                            if (!protos.TryIndex(entry.Id, out var gun)
                                || !gun.TryComp<GunComponent>(out _, factory)
                                || gun.TryComp<BatterySelfRechargerComponent>(out _, factory))
                                continue;

                            guns++;
                            var supplies = system.WeaponSupplies(new List<string> { entry.Id }, job, kit);
                            if (!supplies.Any(s => protos.TryIndex(s, out var supply) && system.AmmoFits(entry.Id, supply)))
                                problems.Add($"{kit.ID}: {job} gets no ammo for {entry.Id}");
                        }
                    }
                }
            }

            Assert.That(guns, Is.GreaterThan(0));
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        });
    }

    [Test]
    public async Task PocketKitSetsHandThingsOut()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var problems = new List<string>();
            var sets = protos.EnumeratePrototypes<UndecidedLoadoutBackpackSetPrototype>().ToList();
            Assert.That(sets, Is.Not.Empty);

            var items = new HashSet<EntProtoId>();
            foreach (var set in sets)
            {
                if (set.Content.Count == 0)
                    problems.Add($"set {set.ID} hands out nothing");

                foreach (var content in set.Content)
                {
                    if (!protos.TryIndex(content, out var box))
                    {
                        problems.Add($"set {set.ID}: {content} does not exist");
                        continue;
                    }

                    items.Add(content);
                    if (!box.TryComp<SpawnItemsOnUseComponent>(out var spawns, entMan.ComponentFactory))
                        continue;

                    if (spawns.Items.Count == 0)
                        problems.Add($"box {content} is empty");

                    foreach (var item in spawns.Items)
                    {
                        if (item.PrototypeId is not { } id)
                            continue;

                        if (protos.HasIndex(id))
                            items.Add(id);
                        else
                            problems.Add($"box {content}: {id} does not exist");
                    }
                }
            }

            foreach (var proto in protos.EnumeratePrototypes<EntityPrototype>())
            {
                if (!proto.TryComp<UndecidedLoadoutBackpackComponent>(out var kit, entMan.ComponentFactory))
                    continue;

                foreach (var set in kit.PossibleSets)
                {
                    if (!protos.HasIndex(set))
                        problems.Add($"kit {proto.ID}: set {set} does not exist");
                }
            }

            foreach (var item in items)
            {
                Assert.DoesNotThrow(() => entMan.DeleteEntity(entMan.SpawnEntity(item, map.GridCoords)),
                    $"{item} failed to spawn");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        });
    }

    // pick a set, approve it, open the box, the same steps a player takes
    [Test]
    public async Task PocketKitGivesItsBox()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();
        var map = await Pair.CreateTestMap();

        var human = EntityUid.Invalid;
        var kit = EntityUid.Invalid;
        var boxId = string.Empty;
        var weaponId = string.Empty;

        await server.WaitAssertion(() =>
        {
            human = entMan.SpawnEntity(Human, map.GridCoords);
            kit = entMan.SpawnEntity(RifleKit, map.GridCoords);
            var set = protos.Index(entMan.GetComponent<UndecidedLoadoutBackpackComponent>(kit).PossibleSets[0]);
            boxId = set.Content[0].Id;
            Assert.That(protos.Index(set.Content[0]).TryComp<SpawnItemsOnUseComponent>(out var spawns, entMan.ComponentFactory));
            weaponId = spawns!.Items.First(i => protos.Index(i.PrototypeId!.Value)
                .TryComp<GunComponent>(out _, entMan.ComponentFactory)).PrototypeId!.Value.Id;

            entMan.EventBus.RaiseLocalEvent(kit, new UndecidedLoadoutBackpackChangeSetMessage(0));
            entMan.EventBus.RaiseLocalEvent(kit, new UndecidedLoadoutBackpackApproveMessage());
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(kit), "the kit is still there after Approve");
            var box = Find(boxId);
            Assert.That(box, Is.Not.Null, $"Approve gave no {boxId}");
            entMan.EventBus.RaiseLocalEvent(box!.Value, new UseInHandEvent(human));
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(Find(boxId), Is.Null, "the opened box is still there");
            Assert.That(Find(weaponId), Is.Not.Null, $"the box gave no {weaponId}");
        });

        EntityUid? Find(string id)
        {
            foreach (var uid in entMan.GetEntities())
            {
                if (entMan.TryGetComponent(uid, out MetaDataComponent meta) && meta.EntityPrototype?.ID == id
                    && !entMan.IsQueuedForDeletion(uid))
                    return uid;
            }

            return null;
        }
    }
}
