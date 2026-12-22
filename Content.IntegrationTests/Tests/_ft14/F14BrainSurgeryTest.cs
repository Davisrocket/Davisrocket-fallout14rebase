// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._ft14.Enclave;
using Content.Server._ft14.Medical.Surgery;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Server.Mind;
using Content.Shared._ft14.Enclave;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Standing;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

public sealed class F14BrainSurgeryTest : GameTest
{
    private static readonly ProtoId<F14SurgeryPrototype> RemoveBrain = "F14SurgeryRemoveBrain";
    private static readonly ProtoId<F14SurgeryPrototype> InsertBrain = "F14SurgeryInsertBrain";
    private static readonly ProtoId<F14SurgeryPrototype> Lobotomy = "F14SurgeryLobotomize";
    private static readonly ProtoId<F14SurgeryPrototype> Mend = "F14SurgeryMendBrainTissue";
    private static readonly ProtoId<F14SurgeryPrototype> Cavity = "F14SurgeryCavityImplant";

    private static readonly ProtoId<F14SurgeryPrototype> RemoveCharge = "F14SurgeryRemoveEnclaveCharge";

    private static readonly ProtoId<F14SurgeryStepPrototype> Saw = "F14SurgeryStepSawBones";
    private static readonly ProtoId<F14SurgeryStepPrototype> ClampInternal = "F14SurgeryStepClampOrganBleeders";
    private static readonly ProtoId<F14SurgeryStepPrototype> TakeBrain = "F14SurgeryStepRemoveBrain";
    private static readonly ProtoId<F14SurgeryStepPrototype> PutBrain = "F14SurgeryStepInsertBrain";
    private static readonly ProtoId<F14SurgeryStepPrototype> Seal = "F14SurgeryStepSealOrganWound";
    private static readonly ProtoId<F14SurgeryStepPrototype> Lobotomize = "F14SurgeryStepLobotomize";
    private static readonly ProtoId<F14SurgeryStepPrototype> MendBrain = "F14SurgeryStepMendBrainTissue";
    private static readonly ProtoId<F14SurgeryStepPrototype> PutItem = "F14SurgeryStepInsertItem";
    private static readonly ProtoId<F14SurgeryStepPrototype> TakeItem = "F14SurgeryStepRemoveItem";

    private static readonly ProtoId<F14SurgeryStepPrototype> TakeCharge = "F14SurgeryStepRemoveEnclaveCharge";

    private static readonly EntProtoId Clumsy = "F14StatusEffectClumsyLobotomy";
    private static readonly EntProtoId Ratvarian = "F14StatusEffectRatvarianLobotomy";

    private const F14SurgeryMarks Skin = F14SurgeryMarks.Incision | F14SurgeryMarks.SkinRetracted
        | F14SurgeryMarks.BleedersClamped;

    // Longer than any single step
    private const float StepWait = 12f;

    [SidedDependency(Side.Server)] private F14SurgerySystem _surgery = default!;
    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private SharedContainerSystem _containers = default!;
    [SidedDependency(Side.Server)] private SharedHandsSystem _hands = default!;
    [SidedDependency(Side.Server)] private InventorySystem _inventory = default!;
    [SidedDependency(Side.Server)] private EnclaveMicroBombSystem _microBomb = default!;
    [SidedDependency(Side.Server)] private MindSystem _minds = default!;
    [SidedDependency(Side.Server)] private StandingStateSystem _standing = default!;
    [SidedDependency(Side.Server)] private StatusEffectsSystem _effects = default!;

    private EntityUid _patient;
    private EntityUid _surgeon;
    private EntityUid _hemostat;
    private EntityUid _saw;
    private EntityUid _cautery;
    private EntityUid _drill;
    private EntityUid _pen;

    [Test]
    [Description("A brain cut out takes the mind with it, and brings it back when it goes in again.")]
    public async Task BrainOutAndBackKeepsMind()
    {
        await SetUpOperation();

        EntityUid brain = default;
        Entity<MindComponent> mind = default;
        await Server.WaitAssertion(() =>
        {
            brain = Organ("Brain");
            mind = _minds.CreateMind(null);
            _minds.TransferTo(mind, _patient);
            SetMarks("Head", Skin);
        });

        await DoStep("Head", _saw, RemoveBrain, Saw);
        await DoStep("Head", _hemostat, RemoveBrain, ClampInternal);
        await DoStep("Head", _hemostat, RemoveBrain, TakeBrain);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(brain).Body, Is.Null, "the brain is still in");
            Assert.That(_hands.IsHolding((_surgeon, null), brain), "the surgeon is not holding the brain");
            Assert.That(mind.Comp!.OwnedEntity, Is.EqualTo(brain), "the mind did not go with the brain");
        });

        await DoStep("Head", null, InsertBrain, PutBrain);

        // A body with its brain back gets up again.
        await Server.WaitAssertion(() => _standing.Down(_patient, playSound: false, force: true));
        await DoStep("Head", _cautery, InsertBrain, Seal);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(brain).Body, Is.EqualTo(_patient), "the brain did not go in");
            Assert.That(mind.Comp!.OwnedEntity, Is.EqualTo(_patient), "the mind did not come back");
        });
    }

    [Test]
    [Description("A lobotomy that is mended leaves nothing behind.")]
    public async Task LobotomyAndMend()
    {
        await SetUpOperation();

        await Server.WaitAssertion(() => SetMarks("Head", Skin));
        await DoStep("Head", _drill, Lobotomy, Lobotomize);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<F14LobotomizedBrainComponent>(Organ("Brain")));
            Assert.That(_effects.HasStatusEffect(_patient, Clumsy), "not clumsy");
            Assert.That(_effects.HasStatusEffect(_patient, Ratvarian), "speech is unchanged");
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, Organ("Head"), Lobotomy, Lobotomize), Is.False);
        });

        await DoStep("Head", _hemostat, Mend, MendBrain);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<F14LobotomizedBrainComponent>(Organ("Brain")), Is.False);
            Assert.That(_effects.HasStatusEffect(_patient, Clumsy), Is.False, "still clumsy");
            Assert.That(_effects.HasStatusEffect(_patient, Ratvarian), Is.False, "speech still changed");
        });
    }

    [Test]
    [Description("An item goes into the chest and comes out again, and is not lost with the body.")]
    public async Task CavityItem()
    {
        await SetUpOperation();

        await Server.WaitAssertion(() =>
            SetMarks("Torso", Skin | F14SurgeryMarks.BonesSawed | F14SurgeryMarks.RibcageOpen));

        await Hold(_pen);
        await DoStep("Torso", null, Cavity, PutItem);
        await Server.WaitAssertion(() => Assert.That(InChest(), Is.True, "the pen did not go in"));

        await DoStep("Torso", null, Cavity, TakeItem);
        await Server.WaitAssertion(() =>
        {
            Assert.That(InChest(), Is.False, "the pen is still in there");
            Assert.That(_hands.IsHolding((_surgeon, null), _pen), "the surgeon is not holding the pen");
        });

        await DoStep("Torso", null, Cavity, PutItem);
        await Server.WaitAssertion(() =>
        {
            Assert.That(InChest(), Is.True);
            SEntMan.DeleteEntity(_patient);

            Assert.That(SEntMan.EntityExists(_pen), "the pen went with the body");
            Assert.That(_containers.IsEntityInContainer(_pen), Is.False);
        });
    }

    [Test]
    [Description("The Enclave charge can only be cut out while it is knocked out, and is gone after.")]
    public async Task EnclaveChargeRemoval()
    {
        await SetUpOperation();

        await Server.WaitAssertion(() =>
        {
            SetMarks("Head", Skin | F14SurgeryMarks.BonesSawed | F14SurgeryMarks.InternalBleedersClamped);
            Assert.That(_surgery.IsSurgeryValid(_patient, Organ("Head"), SProtoMan.Index(RemoveCharge)), Is.False,
                "offered on someone without a charge");

            _microBomb.Implant(_patient);
            Assert.That(_microBomb.HasCharge(_patient));
        });

        await Hold(_hemostat);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, Organ("Head"), RemoveCharge, TakeCharge), Is.False,
                "a live charge could be cut out");

            var query = SEntMan.EntityQueryEnumerator<EnclaveMicroBombComponent>();
            while (query.MoveNext(out var bomb))
            {
                bomb.EmpDisabledUntil = TimeSpan.MaxValue;
            }
        });

        await DoStep("Head", _hemostat, RemoveCharge, TakeCharge);

        await Server.WaitAssertion(() => Assert.That(_microBomb.HasCharge(_patient), Is.False, "the charge is still in"));
    }

    /// <summary>A gloved and masked surgeon next to someone lying down.</summary>
    private async Task SetUpOperation()
    {
        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coords = TestMap!.GridCoords;
            _patient = SSpawnAtPosition("MobHuman", coords);
            _surgeon = SSpawnAtPosition("MobHuman", coords);
            _hemostat = SSpawnAtPosition("Hemostat", coords);
            _saw = SSpawnAtPosition("Saw", coords);
            _cautery = SSpawnAtPosition("Cautery", coords);
            _drill = SSpawnAtPosition("Drill", coords);
            _pen = SSpawnAtPosition("Pen", coords);
            var gloves = SSpawnAtPosition("ClothingHandsGlovesLatex", coords);
            var mask = SSpawnAtPosition("ClothingMaskSterile", coords);

            // The test map has no air
            foreach (var mob in new[] { _patient, _surgeon })
            {
                SEntMan.RemoveComponent<BarotraumaComponent>(mob);
                SEntMan.RemoveComponent<RespiratorComponent>(mob);
            }

            Assert.That(_inventory.TryEquip(_surgeon, gloves, "gloves", silent: true, force: true));
            Assert.That(_inventory.TryEquip(_surgeon, mask, "mask", silent: true, force: true));

            _standing.Down(_patient, playSound: false, force: true);
        });

        await RunTicksSync(5);
    }

    private EntityUid Organ(string category)
    {
        Assert.That(_body.TryGetOrgansWithComponent<OrganComponent>(_patient, out var organs));
        return organs!.Single(o => o.Comp.Category?.Id == category).Owner;
    }

    private void SetMarks(string part, F14SurgeryMarks marks)
    {
        SEntMan.EnsureComponent<F14SurgeryPartComponent>(Organ(part)).Marks = marks;
    }

    private bool InChest()
    {
        return _containers.TryGetContainingContainer((_pen, null, null), out var container)
               && container.Owner == Organ("Torso");
    }

    /// <summary>Drops whatever is in the surgeon's active hand and puts this there instead.</summary>
    private async Task Hold(EntityUid item)
    {
        await Server.WaitAssertion(() =>
        {
            if (_hands.GetActiveItem(_surgeon) == item)
                return;

            if (_hands.GetActiveItem(_surgeon) != null)
                Assert.That(_hands.TryDrop(_surgeon), "surgeon could not put the last thing down");

            Assert.That(_hands.TryPickup(_surgeon, item, animate: false), $"could not pick up {SToPrettyString(item)}");
        });

        await RunTicksSync(5);
    }

    /// <summary>Does one step on a part. A null tool means what the step needs is already in hand.</summary>
    private async Task DoStep(
        string part,
        EntityUid? tool,
        ProtoId<F14SurgeryPrototype> surgery,
        ProtoId<F14SurgeryStepPrototype> step)
    {
        if (tool is { } item)
            await Hold(item);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, Organ(part), surgery, step), $"{step} was refused");
        });

        await RunSeconds(StepWait);
    }
}
