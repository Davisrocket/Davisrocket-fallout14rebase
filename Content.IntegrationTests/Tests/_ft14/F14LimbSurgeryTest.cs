// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._ft14.Medical.Surgery;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Standing;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

public sealed class F14LimbSurgeryTest : GameTest
{
    private static readonly ProtoId<F14SurgeryPrototype> Open = "F14SurgeryOpenIncision";
    private static readonly ProtoId<F14SurgeryPrototype> Remove = "F14SurgeryRemovePart";
    private static readonly ProtoId<F14SurgeryPrototype> Attach = "F14SurgeryAttachLeftArm";
    private static readonly ProtoId<F14SurgeryStepPrototype> Incision = "F14SurgeryStepOpenIncisionScalpel";
    private static readonly ProtoId<F14SurgeryStepPrototype> Retract = "F14SurgeryStepRetractSkin";
    private static readonly ProtoId<F14SurgeryStepPrototype> Clamp = "F14SurgeryStepClampBleeders";
    private static readonly ProtoId<F14SurgeryStepPrototype> Saw = "F14SurgeryStepSawFeature";
    private static readonly ProtoId<F14SurgeryStepPrototype> ClampInternal = "F14SurgeryStepClampFeatureBleeders";
    private static readonly ProtoId<F14SurgeryStepPrototype> Amputate = "F14SurgeryStepRemoveFeature";
    private static readonly ProtoId<F14SurgeryStepPrototype> Insert = "F14SurgeryStepInsertLeftArm";
    private static readonly ProtoId<F14SurgeryStepPrototype> Seal = "F14SurgeryStepSealWounds";

    private const string LeftHand = "left";

    // Long enough for the longest step
    private const float StepWait = 15f;

    [SidedDependency(Side.Server)] private F14SurgerySystem _surgery = default!;
    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private SharedContainerSystem _container = default!;
    [SidedDependency(Side.Server)] private SharedHandsSystem _hands = default!;
    [SidedDependency(Side.Server)] private InventorySystem _inventory = default!;
    [SidedDependency(Side.Server)] private StandingStateSystem _standing = default!;

    private EntityUid _patient;
    private EntityUid _surgeon;
    private EntityUid _torso;
    private EntityUid _arm;
    private EntityUid _hand;
    private EntityUid _held;
    private EntityUid _severed;
    private EntityUid _scalpel;
    private EntityUid _retractor;
    private EntityUid _hemostat;
    private EntityUid _saw;
    private EntityUid _cautery;

    [Test]
    [Description("Takes an arm off with its hand, then puts it back and uses the hand again.")]
    public async Task AmputateAndReattachArm()
    {
        await SetUpOperation();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Offers(_torso, Remove), Is.False, "the torso can be removed");
            Assert.That(Offers(_torso, Attach), Is.False, "an arm can be put on a body that has it");
        });

        await OpenUp(_arm);
        await DoStep(_saw, _arm, Remove, Saw);
        await DoStep(_hemostat, _arm, Remove, ClampInternal);
        await DoStep(_saw, _arm, Remove, Amputate);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(_arm).Body, Is.Not.EqualTo(_patient), "arm still attached");
            Assert.That(SComp<OrganComponent>(_hand).Body, Is.Not.EqualTo(_patient), "hand did not go with the arm");
            Assert.That(_hands.TryGetHand((_patient, null), LeftHand, out _), Is.False, "hand slot still there");
            Assert.That(SEntMan.EntityExists(_held), "held item vanished");
            Assert.That(_container.IsEntityInContainer(_held), Is.False, "held item was not dropped");

            _severed = SComp<OrganComponent>(_arm).Body!.Value;
            Assert.That(SComp<OrganComponent>(_hand).Body, Is.EqualTo(_severed));
            Assert.That(_hands.IsHolding((_surgeon, null), _severed), "surgeon is not holding the arm");
            Assert.That(Offers(_torso, Attach), "attaching is not on offer");
        });

        await OpenUp(_torso);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, _torso, Attach, Insert), $"{Insert} was refused");
        });
        await RunSeconds(StepWait);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(_arm).Body, Is.EqualTo(_patient), "arm not attached");
            Assert.That(SComp<OrganComponent>(_hand).Body, Is.EqualTo(_patient), "hand not attached");
            Assert.That(SEntMan.EntityExists(_severed), Is.False, "empty shell left behind");
            Assert.That(Offers(_torso, Attach), "unsealed arm is not on offer to seal");
        });

        await DoStep(_cautery, _torso, Attach, Seal);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<F14SurgeryPartComponent>(_arm).Marks & F14SurgeryMarks.PartReattached,
                Is.EqualTo(F14SurgeryMarks.None),
                "arm not sealed");
            Assert.That(Offers(_torso, Attach), Is.False, "attaching still on offer");
            Assert.That(_hands.TryPickup(_patient, _held, LeftHand, animate: false), "the hand does not work");
        });
    }

    /// <summary>A gloved and masked surgeon next to a patient lying down with something in their left hand.</summary>
    private async Task SetUpOperation()
    {
        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coords = TestMap!.GridCoords;
            _patient = SSpawnAtPosition("MobHuman", coords);
            _surgeon = SSpawnAtPosition("MobHuman", coords);
            _scalpel = SSpawnAtPosition("Scalpel", coords);
            _retractor = SSpawnAtPosition("Retractor", coords);
            _hemostat = SSpawnAtPosition("Hemostat", coords);
            _saw = SSpawnAtPosition("Saw", coords);
            _cautery = SSpawnAtPosition("Cautery", coords);
            _held = SSpawnAtPosition("Crowbar", coords);
            var gloves = SSpawnAtPosition("ClothingHandsGlovesLatex", coords);
            var mask = SSpawnAtPosition("ClothingMaskSterile", coords);

            // The test map has no air, which would keep bruising the patient and choke the surgeon
            foreach (var mob in new[] { _patient, _surgeon })
            {
                SEntMan.RemoveComponent<BarotraumaComponent>(mob);
                SEntMan.RemoveComponent<RespiratorComponent>(mob);
            }

            Assert.That(_inventory.TryEquip(_surgeon, gloves, "gloves", silent: true, force: true));
            Assert.That(_inventory.TryEquip(_surgeon, mask, "mask", silent: true, force: true));

            _standing.Down(_patient, playSound: false, force: true);
            Assert.That(_standing.IsDown(_patient), "patient is not lying down");
            Assert.That(_hands.TryPickup(_patient, _held, LeftHand, animate: false), "patient could not hold the item");

            _torso = Organ("Torso");
            _arm = Organ("ArmLeft");
            _hand = Organ("HandLeft");
        });

        await RunTicksSync(5);
    }

    private EntityUid Organ(string category)
    {
        Assert.That(_body.TryGetOrgansWithComponent<OrganComponent>(_patient, out var organs));
        return organs!.Single(o => o.Comp.Category?.Id == category).Owner;
    }

    private bool Offers(EntityUid part, ProtoId<F14SurgeryPrototype> surgery)
    {
        return _surgery.IsSurgeryValid(_patient, part, SProtoMan.Index(surgery));
    }

    private async Task OpenUp(EntityUid part)
    {
        await DoStep(_scalpel, part, Open, Incision);
        await DoStep(_retractor, part, Open, Retract);
        await DoStep(_hemostat, part, Open, Clamp);
    }

    /// <summary>Puts the tool in the surgeon's active hand, then does the step.</summary>
    private async Task DoStep(
        EntityUid tool,
        EntityUid part,
        ProtoId<F14SurgeryPrototype> surgery,
        ProtoId<F14SurgeryStepPrototype> step)
    {
        await Server.WaitAssertion(() =>
        {
            if (_hands.GetActiveItem(_surgeon) != tool)
            {
                if (_hands.GetActiveItem(_surgeon) != null)
                    Assert.That(_hands.TryDrop(_surgeon), "surgeon could not put the last tool down");

                Assert.That(_hands.TryPickup(_surgeon, tool, animate: false), $"could not pick up {SToPrettyString(tool)}");
            }
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, part, surgery, step), $"{step} was refused");
        });

        await RunSeconds(StepWait);
    }
}
