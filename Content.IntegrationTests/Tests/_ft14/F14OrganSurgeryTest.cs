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
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Standing;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

public sealed class F14OrganSurgeryTest : GameTest
{
    private static readonly ProtoId<F14SurgeryPrototype> OpenIncision = "F14SurgeryOpenIncision";
    private static readonly ProtoId<F14SurgeryPrototype> OpenRibcage = "F14SurgeryOpenRibcage";
    private static readonly ProtoId<F14SurgeryPrototype> RemoveHeart = "F14SurgeryRemoveHeart";
    private static readonly ProtoId<F14SurgeryPrototype> InsertHeart = "F14SurgeryInsertHeart";
    private static readonly ProtoId<F14SurgeryPrototype> RemoveLungs = "F14SurgeryRemoveLungs";
    private static readonly ProtoId<F14SurgeryPrototype> InsertLungs = "F14SurgeryInsertLungs";

    private static readonly ProtoId<F14SurgeryStepPrototype> Cut = "F14SurgeryStepOpenIncisionScalpel";
    private static readonly ProtoId<F14SurgeryStepPrototype> Retract = "F14SurgeryStepRetractSkin";
    private static readonly ProtoId<F14SurgeryStepPrototype> ClampBleeders = "F14SurgeryStepClampBleeders";
    private static readonly ProtoId<F14SurgeryStepPrototype> Saw = "F14SurgeryStepSawBones";
    private static readonly ProtoId<F14SurgeryStepPrototype> Prise = "F14SurgeryStepPriseOpenBones";
    private static readonly ProtoId<F14SurgeryStepPrototype> ClampInternal = "F14SurgeryStepClampOrganBleeders";
    private static readonly ProtoId<F14SurgeryStepPrototype> TakeHeart = "F14SurgeryStepRemoveHeart";
    private static readonly ProtoId<F14SurgeryStepPrototype> PutHeart = "F14SurgeryStepInsertHeart";
    private static readonly ProtoId<F14SurgeryStepPrototype> TakeLungs = "F14SurgeryStepRemoveLungs";
    private static readonly ProtoId<F14SurgeryStepPrototype> PutLungs = "F14SurgeryStepInsertLungs";
    private static readonly ProtoId<F14SurgeryStepPrototype> Seal = "F14SurgeryStepSealOrganWound";

    private static readonly ProtoId<DamageTypePrototype> Asphyxiation = "Asphyxiation";

    /// <summary>A torso that has been cut open down to the organs.</summary>
    private const F14SurgeryMarks Opened = F14SurgeryMarks.Incision | F14SurgeryMarks.SkinRetracted
        | F14SurgeryMarks.BleedersClamped | F14SurgeryMarks.BonesSawed | F14SurgeryMarks.RibcageOpen
        | F14SurgeryMarks.InternalBleedersClamped;

    // Longer than any single step
    private const float StepWait = 12f;

    [SidedDependency(Side.Server)] private F14SurgerySystem _surgery = default!;
    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private DamageableSystem _damageable = default!;
    [SidedDependency(Side.Server)] private SharedHandsSystem _hands = default!;
    [SidedDependency(Side.Server)] private InventorySystem _inventory = default!;
    [SidedDependency(Side.Server)] private StandingStateSystem _standing = default!;

    private EntityUid _donor;
    private EntityUid _patient;
    private EntityUid _surgeon;
    private EntityUid _scalpel;
    private EntityUid _retractor;
    private EntityUid _hemostat;
    private EntityUid _saw;
    private EntityUid _cautery;

    [Test]
    [Description("A heart is cut out of one body and sewn into another.")]
    public async Task HeartTransplant()
    {
        await SetUpOperation();

        EntityUid heart = default;
        await Server.WaitAssertion(() => heart = Organ(_donor, "Heart"));

        await OpenChest(_donor);
        await DoStep(_donor, _hemostat, RemoveHeart, ClampInternal);
        await DoStep(_donor, _hemostat, RemoveHeart, TakeHeart);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(heart).Body, Is.Null, "the heart is still in the donor");
            Assert.That(_hands.IsHolding((_surgeon, null), heart), "the surgeon is not holding the heart");
            Assert.That(SComp<F14SurgeryOrganHistoryComponent>(heart).OriginalBody, Is.EqualTo(_donor));

            SEntMan.DeleteEntity(Organ(_patient, "Heart"));
        });

        await OpenChest(_patient);
        await DoStep(_patient, null, InsertHeart, PutHeart);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(heart).Body, Is.EqualTo(_patient), "the heart did not go in");
            Assert.That(SComp<ChildOrganComponent>(heart).Parent, Is.EqualTo(Organ(_patient, "Torso")));
            Assert.That(Unsealed(heart), Is.True, "a new organ should need sealing");
        });

        await DoStep(_patient, _cautery, InsertHeart, Seal);

        await Server.WaitAssertion(() => Assert.That(Unsealed(heart), Is.False, "the heart was not sealed in"));
    }

    [Test]
    [Description("Only the organ the surgery asks for can be put in.")]
    public async Task WrongOrganIsRefused()
    {
        await SetUpOperation();

        EntityUid heart = default;
        EntityUid lungs = default;
        await Server.WaitAssertion(() =>
        {
            SEntMan.DeleteEntity(Organ(_patient, "Lungs"));
            SetOpened(_patient);

            heart = SSpawnAtPosition("OrganHumanHeart", TestMap!.GridCoords);
            lungs = SSpawnAtPosition("OrganHumanLungs", TestMap!.GridCoords);
        });

        await Hold(heart);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, Organ(_patient, "Torso"), InsertLungs, PutLungs), Is.False);
        });

        await Hold(lungs);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, _patient, Organ(_patient, "Torso"), InsertLungs, PutLungs), Is.True);
        });
    }

    [Test]
    [Description("Lungs from someone else clear suffocation the first time they go in, and never again.")]
    public async Task FreshLungsHealOnce()
    {
        await SetUpOperation();

        EntityUid lungs = default;
        await Server.WaitAssertion(() =>
        {
            lungs = Organ(_donor, "Lungs");
            SetOpened(_donor);
            SetOpened(_patient);
        });

        await DoStep(_donor, _hemostat, RemoveLungs, TakeLungs);

        await Server.WaitAssertion(() =>
        {
            SEntMan.DeleteEntity(Organ(_patient, "Lungs"));
            Choke();
        });

        await DoStep(_patient, null, InsertLungs, PutLungs);
        await Server.WaitAssertion(() => Assert.That(Suffocation(), Is.EqualTo(FixedPoint2.Zero), "not healed"));
        await DoStep(_patient, _cautery, InsertLungs, Seal);

        await DoStep(_patient, _hemostat, RemoveLungs, TakeLungs);
        await Server.WaitAssertion(Choke);
        await DoStep(_patient, null, InsertLungs, PutLungs);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(lungs).Body, Is.EqualTo(_patient), "the lungs did not go back in");
            Assert.That(Suffocation(), Is.EqualTo(FixedPoint2.New(40)), "healed a second time");
        });
    }

    /// <summary>A gloved and masked surgeon next to two people lying down.</summary>
    private async Task SetUpOperation()
    {
        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coords = TestMap!.GridCoords;
            _donor = SSpawnAtPosition("MobHuman", coords);
            _patient = SSpawnAtPosition("MobHuman", coords);
            _surgeon = SSpawnAtPosition("MobHuman", coords);
            _scalpel = SSpawnAtPosition("Scalpel", coords);
            _retractor = SSpawnAtPosition("Retractor", coords);
            _hemostat = SSpawnAtPosition("Hemostat", coords);
            _saw = SSpawnAtPosition("Saw", coords);
            _cautery = SSpawnAtPosition("Cautery", coords);
            var gloves = SSpawnAtPosition("ClothingHandsGlovesLatex", coords);
            var mask = SSpawnAtPosition("ClothingMaskSterile", coords);

            // The test map has no air
            foreach (var mob in new[] { _donor, _patient, _surgeon })
            {
                SEntMan.RemoveComponent<BarotraumaComponent>(mob);
                SEntMan.RemoveComponent<RespiratorComponent>(mob);
            }

            Assert.That(_inventory.TryEquip(_surgeon, gloves, "gloves", silent: true, force: true));
            Assert.That(_inventory.TryEquip(_surgeon, mask, "mask", silent: true, force: true));

            _standing.Down(_donor, playSound: false, force: true);
            _standing.Down(_patient, playSound: false, force: true);
        });

        await RunTicksSync(5);
    }

    private EntityUid Organ(EntityUid body, string category)
    {
        Assert.That(_body.TryGetOrgansWithComponent<OrganComponent>(body, out var organs));
        return organs!.Single(o => o.Comp.Category?.Id == category).Owner;
    }

    private void SetOpened(EntityUid body)
    {
        SEntMan.EnsureComponent<F14SurgeryPartComponent>(Organ(body, "Torso")).Marks = Opened;
    }

    private bool Unsealed(EntityUid organ)
    {
        return SComp<F14SurgeryPartComponent>(organ).Marks.HasFlag(F14SurgeryMarks.OrganReattached);
    }

    private void Choke()
    {
        var damage = new DamageSpecifier(SProtoMan.Index(Asphyxiation), 40);
        _damageable.TryChangeDamage(_patient, damage, ignoreResistances: true);
        Assert.That(Suffocation(), Is.EqualTo(FixedPoint2.New(40)));
    }

    private FixedPoint2 Suffocation()
    {
        var damage = _damageable.GetPositiveDamage((_patient, SComp<DamageableComponent>(_patient)));
        return damage.DamageDict.GetValueOrDefault(Asphyxiation);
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

    private async Task OpenChest(EntityUid body)
    {
        await DoStep(body, _scalpel, OpenIncision, Cut);
        await DoStep(body, _retractor, OpenIncision, Retract);
        await DoStep(body, _hemostat, OpenIncision, ClampBleeders);
        await DoStep(body, _saw, OpenRibcage, Saw);
        await DoStep(body, _retractor, OpenRibcage, Prise);
    }

    /// <summary>Does one step on the torso. A null tool means what the step needs is already in hand.</summary>
    private async Task DoStep(
        EntityUid body,
        EntityUid? tool,
        ProtoId<F14SurgeryPrototype> surgery,
        ProtoId<F14SurgeryStepPrototype> step)
    {
        if (tool is { } item)
            await Hold(item);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_surgery.TryDoStep(_surgeon, body, Organ(body, "Torso"), surgery, step), $"{step} was refused");
        });

        await RunSeconds(StepWait);
    }
}
