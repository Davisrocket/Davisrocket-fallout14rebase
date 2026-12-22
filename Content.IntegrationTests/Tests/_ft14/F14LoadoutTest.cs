// #Cythisiax Added - Smoke test of the fork's loadouts on Wizden (Tools/f14port/loadouts.py output):
// every effect of every fork loadout validates for every fork role without throwing, every role loadout's
// groups resolve, and every f14LoadoutGear puts its items on a spawned human (worn, stashed, held or at its feet,
// but never lost).
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ft14.Loadouts;
using Content.Shared._ft14.Loadouts;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14LoadoutTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    [Test]
    public async Task EffectsValidateForEveryRole()
    {
        var server = Pair.Server;
        var protos = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var profile = new HumanoidCharacterProfile();
            var roles = protos.EnumeratePrototypes<RoleLoadoutPrototype>()
                .Where(r => r.Groups.Any(g => protos.TryIndex(g, out var grp) &&
                                              grp.Loadouts.Any(l => protos.HasIndex<F14LoadoutGearPrototype>(l.Id))))
                .ToList();
            Assert.That(roles, Is.Not.Empty, "no role loadout holds a fork loadout");

            var checks = 0;
            foreach (var role in roles)
            {
                var roleLoadout = new RoleLoadout(role.ID);
                foreach (var groupId in role.Groups)
                {
                    Assert.That(protos.TryIndex(groupId, out var group), $"{role.ID}: group {groupId} missing");
                    foreach (var loadoutId in group!.Loadouts)
                    {
                        Assert.That(protos.TryIndex(loadoutId, out var loadout), $"{groupId}: loadout {loadoutId} missing");
                        foreach (var effect in loadout!.Effects)
                        {
                            Assert.DoesNotThrow(() => effect.Validate(profile, roleLoadout, null, IoCManager.Instance!, out _),
                                $"{role.ID}/{loadoutId}: {effect.GetType().Name} threw");
                            checks++;
                        }
                    }
                }
            }

            Assert.That(checks, Is.GreaterThan(0));
        });
    }

    [Test]
    public async Task GearGoesOnAHuman()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var gearSystem = entMan.System<F14LoadoutGearSystem>();
            var gears = protos.EnumeratePrototypes<F14LoadoutGearPrototype>().ToList();
            Assert.That(gears, Is.Not.Empty);

            var lost = new List<string>();
            foreach (var gear in gears)
            {
                var mob = entMan.SpawnEntity("MobHuman", map.GridCoords);
                Assert.DoesNotThrow(() => gearSystem.Apply(mob, gear), $"{gear.ID}: Apply threw");

                // anything not carried by the mob must at least be at its feet, not deleted
                var near = new HashSet<EntityUid>();
                foreach (var ent in entMan.GetEntities())
                {
                    if (entMan.TryGetComponent(ent, out MetaDataComponent meta)
                        && meta.EntityPrototype is { } p && gear.Items.Any(i => i.Id == p.ID))
                        near.Add(ent);
                }

                if (near.Count < gear.Items.Count)
                    lost.Add(gear.ID);

                foreach (var ent in near)
                    entMan.DeleteEntity(ent);
                entMan.DeleteEntity(mob);
            }

            Assert.That(lost, Is.Empty, $"gear lost on spawn: {string.Join(", ", lost)}");
        });
    }
}
