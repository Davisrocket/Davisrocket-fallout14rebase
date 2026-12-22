// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._ft14.Medical.Surgery;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Standing;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

public sealed class F14SurgeryTest : GameTest
{
    private static readonly ProtoId<F14SurgeryPrototype> TendBrute = "F14SurgeryTendWoundsBrute";
    private static readonly ProtoId<F14SurgeryStepPrototype> Incision = "F14SurgeryStepCarefulIncisionScalpel";
    private static readonly ProtoId<F14SurgeryStepPrototype> Repair = "F14SurgeryStepRepairBruteTissue";
    private static readonly ProtoId<F14SurgeryStepPrototype> Seal = "F14SurgeryStepSealTendWound";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";
    private static readonly ProtoId<DamageGroupPrototype> Brute = "Brute";

    // Long enough for a step, and for the repair step to repeat until the patient is healed
    private const float StepWait = 15f;

    [SidedDependency(Side.Server)] private F14SurgerySystem _surgery = default!;
    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private DamageableSystem _damageable = default!;
    [SidedDependency(Side.Server)] private SharedHandsSystem _hands = default!;
    [SidedDependency(Side.Server)] private InventorySystem _inventory = default!;
    [SidedDependency(Side.Server)] private StandingStateSystem _standing = default!;
    [SidedDependency(Side.Server)] private ILocalizationManager _loc = default!;

    private EntityUid _patient;
    private EntityUid _surgeon;
    private EntityUid _torso;
    private EntityUid _gloves;
    private EntityUid _scalpel;
    private EntityUid _hemostat;
    private EntityUid _cautery;

    [Test]
    [Description("Cuts a bruised patient open, mends them and closes them again.")]
    public async Task TendWounds()
    {
        await SetUpOperation();

        await DoStep(_scalpel, Incision);
        await Server.WaitAssertion(() => Assert.That(HasIncision(), Is.True, "no incision after the first step"));

        await DoStep(_hemostat, Repair);
        await DoStep(_cautery, Seal);

        await Server.WaitAssertion(() =>
        {
            var damage = _damageable.GetDamagePerGroup(_patient);
            Assert.That(damage.GetValueOrDefault(Brute), Is.EqualTo(FixedPoint2.Zero), "brute damage left");
            Assert.That(HasIncision(), Is.False, "incision left open");

            var dna = SComp<DnaComponent>(_patient).DNA!;
            foreach (var item in new[] { _gloves, _scalpel })
            {
                Assert.That(SComp<F14SurgeryDirtinessComponent>(item).Dirtiness, Is.GreaterThan(FixedPoint2.Zero),
                    $"{SToPrettyString(item)} did not get dirty");
                Assert.That(SComp<F14SurgeryCrossContaminationComponent>(item).DNAs, Does.Contain(dna),
                    $"{SToPrettyString(item)} did not pick up the patient's DNA");
            }
        });
    }

    [Test]
    [Description("A step can't be done before the ones ahead of it.")]
    public async Task StepOutOfOrderIsRefused()
    {
        await SetUpOperation();
        await Hold(_hemostat);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, _torso, TendBrute, Repair), Is.False);
        });

        await RunSeconds(StepWait);
        await Server.WaitAssertion(() => Assert.That(HasIncision(), Is.False));
    }

    [Test]
    [Description("Nothing can be operated on with surgery switched off.")]
    public async Task DisabledSurgeryDoesNothing()
    {
        await OverrideCVar(Side.Server, F14SurgeryCVars.Enabled, false);
        await SetUpOperation();
        await Hold(_scalpel);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, _torso, TendBrute, Incision), Is.False);
        });

        await RunSeconds(StepWait);
        await Server.WaitAssertion(() => Assert.That(HasIncision(), Is.False));
    }

    [Test]
    [Description("Every surgery and step has its texts, and no surgery requires itself in a circle.")]
    public async Task SurgeryPrototypesAreSound()
    {
        await Server.WaitAssertion(() =>
        {
            var surgeries = SProtoMan.EnumeratePrototypes<F14SurgeryPrototype>().ToList();
            Assert.That(surgeries, Is.Not.Empty);

            Assert.Multiple(() =>
            {
                foreach (var surgery in surgeries)
                {
                    Assert.That(_loc.HasString(surgery.Name), $"{surgery.ID}: missing locale {surgery.Name}");

                    foreach (var step in surgery.Steps)
                    {
                        Assert.That(SProtoMan.HasIndex(step), $"{surgery.ID}: no step {step}");
                    }

                    var seen = new HashSet<string> { surgery.ID };
                    var next = surgery.Requirement;
                    while (next is { } id)
                    {
                        if (!seen.Add(id) || !SProtoMan.TryIndex(id, out var required))
                        {
                            Assert.Fail($"{surgery.ID}: requirement chain breaks or loops at {id}");
                            break;
                        }

                        next = required.Requirement;
                    }
                }

                foreach (var step in SProtoMan.EnumeratePrototypes<F14SurgeryStepPrototype>())
                {
                    Assert.That(_loc.HasString(step.Name), $"{step.ID}: missing locale {step.Name}");
                    Assert.That(_loc.HasString(step.Popup), $"{step.ID}: missing locale {step.Popup}");
                }
            });
        });
    }

    /// <summary>A gloved and masked surgeon with three tools, next to a bruised patient lying down.</summary>
    private async Task SetUpOperation()
    {
        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coords = TestMap!.GridCoords;
            _patient = SSpawnAtPosition("MobHuman", coords);
            _surgeon = SSpawnAtPosition("MobHuman", coords);
            _scalpel = SSpawnAtPosition("Scalpel", coords);
            _hemostat = SSpawnAtPosition("Hemostat", coords);
            _cautery = SSpawnAtPosition("Cautery", coords);
            _gloves = SSpawnAtPosition("ClothingHandsGlovesLatex", coords);
            var mask = SSpawnAtPosition("ClothingMaskSterile", coords);

            // The test map has no air, which would keep bruising the patient and choke the surgeon
            foreach (var mob in new[] { _patient, _surgeon })
            {
                SEntMan.RemoveComponent<BarotraumaComponent>(mob);
                SEntMan.RemoveComponent<RespiratorComponent>(mob);
            }

            Assert.That(_inventory.TryEquip(_surgeon, _gloves, "gloves", silent: true, force: true));
            Assert.That(_inventory.TryEquip(_surgeon, mask, "mask", silent: true, force: true));

            _standing.Down(_patient, playSound: false, force: true);
            Assert.That(_standing.IsDown(_patient), "patient is not lying down");

            var blunt = new DamageSpecifier(SProtoMan.Index(Blunt), 40);
            _damageable.TryChangeDamage(_patient, blunt, ignoreResistances: true);
            Assert.That(_damageable.GetDamagePerGroup(_patient).GetValueOrDefault(Brute),
                Is.GreaterThan(FixedPoint2.Zero));

            Assert.That(_body.TryGetOrgansWithComponent<OrganComponent>(_patient, out var organs));
            _torso = organs!.Single(o => o.Comp.Category?.Id == "Torso").Owner;
        });

        await RunTicksSync(5);
    }

    /// <summary>Drops whatever the surgeon has and puts the tool in their active hand.</summary>
    private async Task Hold(EntityUid tool)
    {
        await Server.WaitAssertion(() =>
        {
            if (_hands.GetActiveItem(_surgeon) != null)
                Assert.That(_hands.TryDrop(_surgeon), "surgeon could not put the last tool down");

            Assert.That(_hands.TryPickup(_surgeon, tool, animate: false), $"could not pick up {SToPrettyString(tool)}");
        });

        await RunTicksSync(5);
    }

    private async Task DoStep(EntityUid tool, ProtoId<F14SurgeryStepPrototype> step)
    {
        await Hold(tool);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, _torso, TendBrute, step), $"{step} was refused");
        });

        await RunSeconds(StepWait);
    }

    private bool HasIncision()
    {
        return STryComp<F14SurgeryPartComponent>(_torso, out var part)
               && (part.Marks & F14SurgeryMarks.Incision) != 0;
    }
}
