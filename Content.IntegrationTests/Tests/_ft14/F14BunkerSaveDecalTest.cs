// #Cythisiax Added - a bunker with dirt or paint on its floor has to save and load again, and old suits can't come back
// pointing at pieces the game no longer has.
#nullable enable
using System.IO;
using System.Numerics;
using System.Reflection;
using Content.IntegrationTests.Fixtures;
using Content.Server._ft14.Bunkers;
using Content.Server._ft14.Saves;
using Content.Server.Decals;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14BunkerSaveDecalTest : GameTest
{
    [Test]
    public async Task BunkerWithDirtyFloorSaves()
    {
        var map = await Pair.CreateTestMap();
        var server = Pair.Server;
        await server.WaitAssertion(() =>
        {
            var entMan = server.EntMan;
            var decals = entMan.System<DecalSystem>();
            var loader = entMan.System<MapLoaderSystem>();
            var bunkers = entMan.System<PersonalBunkerSystem>();
            var saving = typeof(PersonalBunkerSystem).GetField("_savingGrid", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var area = Box2.CenteredAround(Vector2.Zero, new Vector2(8, 8));

            EntityUid grid = map.Grid;
            Assert.That(decals.TryAddDecal("Dirt", new EntityCoordinates(grid, new Vector2(0.25f, 0.25f)), out _), "no dirt was placed");

            using var writer = new StringWriter();
            saving.SetValue(bunkers, grid);
            try
            {
                Assert.That(loader.TrySaveGrid(grid, writer, new SerializationOptions
                    { MissingEntityBehaviour = MissingEntityBehaviour.Ignore, ExpectPreInit = false }), "the bunker didn't save");
            }
            finally { saving.SetValue(bunkers, null); }

            var text = entMan.System<OldSaveRepairSystem>().Repair(PersonalBunkerSystem.DropDeadEntries(writer.ToString()));
            using var reader = new StringReader(text);
            Assert.That(loader.TryLoadGrid(reader, "dirty bunker", out var loadedMap, out var loadedGrid,
                new DeserializationOptions { InitializeMaps = true }), "the saved bunker didn't open");
            Assert.That(decals.GetDecalsIntersecting(loadedGrid!.Value.Owner, area), Has.Count.EqualTo(1), "the dirt is gone");
            entMan.DeleteEntity(loadedMap!.Value.Owner);
        });
    }

    [Test]
    public async Task SuitForgetsPiecesThatAreGone()
    {
        const string save = """
            entities:
            - proto: N14ClothingOuterPowerArmorRaider
              entities:
              - uid: 2
                components:
                - type: ToggleableClothing
                  clothingUids:
                    3: head
                    4: shoes
                    9: gloves
            - proto: ClothingHeadHatWelding
              entities:
              - uid: 3
            - proto: N14ClothingPABootsDark
              entities:
              - uid: 4
            """;

        await Pair.Server.WaitAssertion(() =>
        {
            var repaired = Pair.Server.EntMan.System<OldSaveRepairSystem>().Repair(save);
            Assert.Multiple(() =>
            {
                Assert.That(repaired, Does.Contain("3: head"), "a piece that's still there was dropped");
                Assert.That(repaired, Does.Not.Contain("4: shoes"), "still points at boots the game no longer has");
                Assert.That(repaired, Does.Not.Contain("9: gloves"), "still points at a piece that isn't in the save");
            });
        });
    }
}
