// #Cythisiax Added - every recipe a blueprint teaches exists and makes something that spawns, and the 40mm utility
// rounds do what they are for when they land.
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Chemistry.Components;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14BlueprintTest : GameTest
{
    private static readonly EntProtoId FlashEffect = "GrenadeFlashEffect";
    private static readonly EntProtoId FlashbangPayload = "Misfits40mmFlashbangPayload";

    private static readonly EntProtoId[] SmokePayloads =
    {
        "Misfits40mmSmokePayload",
        "Misfits40mmWhitePhosphorusPayload",
        "Misfits40mmTearGasPayload",
    };

    public override PoolSettings PoolSettings => new() { Dirty = true };

    [Test]
    public async Task BlueprintRecipesMakeSomething()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var results = new HashSet<EntProtoId>();
            var problems = new List<string>();

            foreach (var proto in protos.EnumeratePrototypes<EntityPrototype>())
            {
                if (!proto.TryComp<BlueprintComponent>(out var blueprint, entMan.ComponentFactory))
                    continue;

                foreach (var recipeId in blueprint.ProvidedRecipes)
                {
                    if (!protos.TryIndex(recipeId, out var recipe))
                        problems.Add($"{proto.ID}: recipe {recipeId} does not exist");
                    else if (recipe.Result is { } result)
                        results.Add(result);
                    else if (recipe.ResultReagents is not { Count: > 0 })
                        problems.Add($"{proto.ID}: recipe {recipeId} makes nothing");
                }
            }

            Assert.That(results, Is.Not.Empty, "no blueprint teaches any recipe");

            foreach (var result in results)
            {
                if (!protos.HasIndex(result))
                {
                    problems.Add($"result {result} does not exist");
                    continue;
                }

                Assert.DoesNotThrow(() => entMan.DeleteEntity(entMan.SpawnEntity(result, map.GridCoords)),
                    $"{result} failed to spawn");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        });
    }

    [Test]
    public async Task UtilityRoundsGoOff()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var map = await Pair.CreateTestMap();

        foreach (var payload in SmokePayloads)
        {
            var uid = EntityUid.Invalid;
            await server.WaitPost(() => uid = entMan.SpawnEntity(payload, map.GridCoords));
            await Pair.RunTicksSync(5);

            await server.WaitAssertion(() =>
            {
                Assert.That(entMan.Deleted(uid), $"{payload} was not cleaned up");
                var clouds = entMan.AllEntities<SmokeComponent>().Select(c => c.Owner).ToList();
                Assert.That(clouds, Is.Not.Empty, $"{payload} made no cloud");

                foreach (var cloud in clouds)
                    entMan.DeleteEntity(cloud);
            });
        }

        await server.WaitAssertion(() =>
        {
            entMan.SpawnEntity(FlashbangPayload, map.GridCoords);
            Assert.That(entMan.GetEntities()
                    .Any(e => entMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID == FlashEffect.Id),
                $"{FlashbangPayload} made no flash");
        });
    }
}
