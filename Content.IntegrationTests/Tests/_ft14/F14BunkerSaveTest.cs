// #Cythisiax Added - opens every saved bunker and market listing in a folder the way the server does and checks that
// nothing in them went missing. The saves belong to players, so they stay out of the repo: point the F14_BUNKER_SAVES
// and F14_MARKET_SAVES environment variables at the folders, without them this is skipped.
#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ft14.Bunkers;
using Content.Server._ft14.Saves;
using Content.Shared._ft14.Bunkers;
using Content.Shared.Clothing.Components;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Log;
using Robust.Shared.Map.Events;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14BunkerSaveTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true, Destructive = true };

    [Test]
    [TestCase("F14_BUNKER_SAVES", true)]
    [TestCase("F14_MARKET_SAVES", false)]
    public async Task EverySaveOpensWhole(string folderVariable, bool grid)
    {
        var folder = Environment.GetEnvironmentVariable(folderVariable);
        if (string.IsNullOrEmpty(folder))
            Assert.Ignore($"{folderVariable} is not set");

        var files = Directory.GetFiles(folder!, "*.yml");
        Assert.That(files, Is.Not.Empty, "no saves in the folder");

        var server = Pair.Server;
        // old saves carry components the port dropped, those get logged as errors but don't stop the load
        server.ResolveDependency<IConfigurationManager>().SetCVar(RTCVars.FailureLogLevel, LogLevel.Fatal);
        var entMan = server.EntMan;
        var loader = entMan.System<MapLoaderSystem>();
        var displays = entMan.System<BunkerDisplayWeaponSystem>();
        var repair = entMan.System<OldSaveRepairSystem>();

        var failed = new List<string>();
        var missing = new Dictionary<string, int>();
        var usable = new List<string>();
        var broken = new List<string>();
        var checkedItems = 0;
        var displaysChecked = 0;
        foreach (var file in files)
        {
            await server.WaitPost(() =>
            {
                try
                {
                    var text = File.ReadAllText(file);
                    text = repair.Repair(grid ? PersonalBunkerSystem.DropDeadEntries(text) : text);
                    var expected = CountSaved(entMan, text);
                    var before = CountExisting(entMan);

                    using var reader = new StringReader(text);
                    var options = new DeserializationOptions { InitializeMaps = true };
                    EntityUid? loaded = null;
                    if (grid && loader.TryLoadGrid(reader, Path.GetFileName(file), out var map, out _, options))
                        loaded = map.Value.Owner;
                    else if (!grid && loader.TryLoadEntity(reader, Path.GetFileName(file), out var item))
                        loaded = item.Value.Owner;

                    if (loaded == null)
                    {
                        failed.Add(Path.GetFileName(file));
                        return;
                    }

                    var after = CountExisting(entMan);
                    foreach (var (id, count) in expected)
                    {
                        checkedItems += count;
                        var lost = count - (after.GetValueOrDefault(id) - before.GetValueOrDefault(id));
                        if (lost > 0)
                            missing[id] = missing.GetValueOrDefault(id) + lost;
                    }

                    // weapons on display stay decorations: the bunker does this to everything in it when it opens
                    var shown = new List<EntityUid>();
                    var query = entMan.AllEntityQueryEnumerator<BunkerDisplayWeaponComponent>();
                    while (query.MoveNext(out var uid, out _))
                        shown.Add(uid);
                    foreach (var uid in shown.Where(entMan.EntityExists))
                    {
                        displays.Decommission(uid);
                        displaysChecked++;
                        if (entMan.HasComponent<GunComponent>(uid)
                            || entMan.TryGetComponent<MeleeWeaponComponent>(uid, out var melee) && melee.Damage.GetTotal() > 1)
                            usable.Add($"{entMan.ToPrettyString(uid)} in {Path.GetFileName(file)}");
                    }

                    // a suit pointing at pieces that are gone stops players near it from getting the world at all
                    var suits = entMan.AllEntityQueryEnumerator<ToggleableClothingComponent>();
                    while (suits.MoveNext(out var uid, out var suit))
                    {
                        if (suit.ClothingUids.Keys.Any(piece => !entMan.EntityExists(piece)))
                            broken.Add($"{entMan.ToPrettyString(uid)} in {Path.GetFileName(file)}");
                    }

                    entMan.DeleteEntity(loaded.Value);
                }
                catch (Exception e)
                {
                    failed.Add($"{Path.GetFileName(file)}: {e.Message}");
                }
            });
        }

        await TestContext.Out.WriteLineAsync($"{files.Length} saves, {checkedItems} items and {displaysChecked} display weapons checked");
        Assert.Multiple(() =>
        {
            Assert.That(failed, Is.Empty, $"{failed.Count} of {files.Length} saves didn't open:\n{string.Join('\n', failed)}");
            Assert.That(usable, Is.Empty, $"display weapons that still work:\n{string.Join('\n', usable)}");
            Assert.That(broken, Is.Empty, $"suits pointing at pieces that are gone:\n{string.Join('\n', broken)}");
            Assert.That(missing, Is.Empty, $"went missing:\n{string.Join('\n', missing.OrderByDescending(x => x.Value).Select(x => $"{x.Value} {x.Key}"))}");
        });
    }

    // what the save holds, by prototype, leaving out things the game no longer has
    private static Dictionary<string, int> CountSaved(IEntityManager entMan, string text)
    {
        var migration = new BeforeEntityReadEvent();
        entMan.EventBus.RaiseEvent(EventSource.Local, migration);

        var items = new Dictionary<string, (string Id, string Parent)>();
        var root = (MappingDataNode) DataNodeParser.ParseYamlStream(new StringReader(text)).First().Root;
        foreach (var group in root.Get<SequenceDataNode>("entities").Cast<MappingDataNode>())
        {
            var id = group.Get<ValueDataNode>("proto").Value;
            id = migration.RenamedPrototypes.GetValueOrDefault(id, id);
            foreach (var entity in group.Get<SequenceDataNode>("entities").Cast<MappingDataNode>())
            {
                var parent = "invalid";
                if (entity.TryGet<SequenceDataNode>("components", out var components))
                {
                    foreach (var component in components.Cast<MappingDataNode>())
                    {
                        if (component.Get<ValueDataNode>("type").Value == "Transform"
                            && component.TryGet<ValueDataNode>("parent", out var node))
                            parent = node.Value;
                    }
                }

                items[entity.Get<ValueDataNode>("uid").Value] = (id, parent);
            }
        }

        // things inside something that's gone go with it, like the parts of a machine
        bool Gone(string uid)
        {
            for (var depth = 0; depth < 128 && items.TryGetValue(uid, out var item); depth++)
            {
                if (migration.DeletedPrototypes.Contains(item.Id))
                    return true;
                uid = item.Parent;
            }

            return false;
        }

        var counts = new Dictionary<string, int>();
        foreach (var (uid, item) in items)
        {
            if (item.Id.Length > 0 && !Gone(uid))
                counts[item.Id] = counts.GetValueOrDefault(item.Id) + 1;
        }

        return counts;
    }

    private static Dictionary<string, int> CountExisting(IEntityManager entMan)
    {
        var counts = new Dictionary<string, int>();
        var query = entMan.AllEntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var meta))
        {
            if (meta.EntityPrototype?.ID is { } id && meta.EntityLifeStage < EntityLifeStage.Terminating)
                counts[id] = counts.GetValueOrDefault(id) + 1;
        }

        return counts;
    }
}
