// #Cythisiax Added - F14 port: every species (Fallout and kept fork species) must spawn on Wizden nubody
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Utility;
using Content.Shared.Body;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._ft14;

public sealed class F14SpeciesSpawnTest : GameTest
{
    // Wizden's species plus the port's own (Content.FT14/Resources), which PrototypesOfKind doesn't scan
    private static string[] _species = GameDataScrounger.PrototypesOfKind<SpeciesPrototype>()
        .Concat(GameDataScrounger.Ft14PrototypesOfKind<SpeciesPrototype>())
        .Distinct()
        .ToArray();

    // deathclaws are simple mobs with one whole sprite in the fork too (EnumerateParents can't see their abstract bases)
    private static readonly HashSet<string> WholeSpriteSpecies = ["Deathclaw", "DeathclawAdolescent", "DeathclawHatchling", "BwonsamdiDeathclaw"];

    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private HumanoidProfileSystem _humanoidProfile = default!;
    [SidedDependency(Side.Server)] private SharedVisualBodySystem _visualBody = default!;

    [Test]
    [TestCaseSource(nameof(_species))]
    [Description("Spawns each species' own mob and lobby doll, applies a random profile and checks the nubody organs carry it.")]
    public async Task SpeciesMobAndDollSpawn(string species)
    {
        await Server.WaitAssertion(() =>
        {
            var proto = SProtoMan.Index<SpeciesPrototype>(species);
            foreach (var id in new[] { proto.Prototype, proto.DollPrototype })
            {
                var mob = SSpawn(id);

                // simple-mob species (deathclaw, kobold, monkey) have no humanoid profile by design
                if (SEntMan.TryGetComponent<HumanoidProfileComponent>(mob, out var humanoid))
                {
                    var profile = HumanoidCharacterProfile.RandomWithSpecies(species);
                    _humanoidProfile.ApplyProfileTo(mob, profile);
                    _visualBody.ApplyProfileTo(mob, profile);

                    Assert.That(humanoid.Species.Id, Is.EqualTo(species), $"{id}: species not applied");
                    // robots (borg chassis) and deathclaws (simple mobs) are whole-sprite bodies, as in the fork,
                    // so only species built on humanoid nubody parts need visual organs
                    var wholeSprite = SEntMan.HasComponent<BorgChassisComponent>(mob)
                        || WholeSpriteSpecies.Contains(species);
                    if (!wholeSprite)
                    {
                        Assert.That(_body.TryGetOrgansWithComponent<VisualOrganComponent>(mob, out var organs) && organs.Count > 0,
                            $"{id}: humanoid species mob has no visual nubody organs");
                    }
                }

                SDeleteNow(mob);
            }
        });
    }
}
