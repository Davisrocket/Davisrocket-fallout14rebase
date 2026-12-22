// #Cythisiax Added - a body without a brain can't be brought back, one with its brain back can.
#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._ft14.Medical.OrganLoss;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14BrainlessReviveTest : GameTest
{
    [SidedDependency(Side.Server)] private MobStateSystem _mobState = null!;

    [Test]
    public async Task BrainlessStaysDead()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var body = SEntMan.SpawnEntity("MobHuman", map.GridCoords);
            SEntMan.AddComponent<F14DebrainedComponent>(body);
            _mobState.ChangeMobState(body, MobState.Dead);
            Assert.That(_mobState.IsDead(body), "without a brain it can still die");

            _mobState.ChangeMobState(body, MobState.Critical);
            Assert.That(_mobState.IsDead(body), "came back without a brain");

            SEntMan.RemoveComponent<F14DebrainedComponent>(body);
            _mobState.ChangeMobState(body, MobState.Critical);
            Assert.That(_mobState.IsCritical(body), "did not come back with its brain in");
            SEntMan.DeleteEntity(body);
        });
    }
}
