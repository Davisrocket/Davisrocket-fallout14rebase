// #Cythisiax Added - losing limbs on Wizden nubody, reworked from the fork's Shitmed leg handling and missing-part
// equipment block (SharedBodySystem). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Server.Gravity;
using Content.Shared._ft14.Medical.LimbLoss;
using Content.Shared.Body;
using Content.Shared.Gravity;
using Content.Shared.Inventory;
using Content.Shared.Movement.Components;
using Content.Shared.Standing;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._ft14;

public sealed class F14LimbLossTest : GameTest
{
    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private DetachableOrganSystem _detach = default!;
    [SidedDependency(Side.Server)] private OrganRelationSystem _relation = default!;
    [SidedDependency(Side.Server)] private SharedContainerSystem _container = default!;
    [SidedDependency(Side.Server)] private InventorySystem _inventory = default!;
    [SidedDependency(Side.Server)] private StandingStateSystem _standing = default!;
    [SidedDependency(Side.Server)] private GravitySystem _gravity = default!;

    private EntityUid _patient;
    private EntityUid _torso;

    [Test]
    [Description("A body that loses a leg falls, is slower and cannot stand until the leg is back.")]
    public async Task LoseAndRegainLegs()
    {
        await SetUpPatient();

        EntityUid shoes = default;
        EntityUid left = default;
        EntityUid right = default;
        var speed = 0f;

        await Server.WaitAssertion(() =>
        {
            shoes = SSpawnAtPosition("ClothingShoesColorBlack", TestMap!.GridCoords);
            Assert.That(_inventory.TryEquip(_patient, shoes, "shoes", silent: true, force: true));
            speed = Speed();
            left = Organ("LegLeft");
            right = Organ("LegRight");

            // Swapped in place: nothing happens.
            var shell = _detach.Detach(left);
            Assert.That(shell, Is.Not.Null);
            PutBack(left);
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<F14LimbLossComponent>(_patient), Is.False, "a swap left a trace");
            Assert.That(_standing.IsDown(_patient), Is.False, "a swap knocked the patient down");
            Assert.That(_detach.Detach(left), Is.Not.Null);
        });

        await RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_standing.IsDown(_patient), "did not fall");
            Assert.That(_standing.Stand(_patient), Is.False, "stood up on one leg");
            Assert.That(Speed(), Is.LessThan(speed));
            Assert.That(Speed(), Is.GreaterThan(0f));
            Assert.That(Worn("shoes"), Is.EqualTo(shoes), "one foot is enough for shoes");
            Assert.That(_detach.Detach(right), Is.Not.Null);
        });

        await RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_standing.IsDown(_patient));
            Assert.That(Speed(), Is.GreaterThan(0f), "cannot crawl without legs");
            Assert.That(Worn("shoes"), Is.Null, "shoes stayed on without feet");
            Assert.That(_inventory.CanEquip(_patient, shoes, "shoes", out _), Is.False, "shoes go on without feet");

            PutBack(left);
            PutBack(right);
        });

        // Time to get up.
        await RunSeconds(10);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<F14LimbLossComponent>(_patient), Is.False);
            Assert.That(_standing.IsDown(_patient), Is.False, "did not get up");
            Assert.That(Speed(), Is.EqualTo(speed).Within(0.001f));
            Assert.That(_inventory.CanEquip(_patient, shoes, "shoes", out _), "shoes refused with both feet back");
        });
    }

    [Test]
    [Description("One hand is enough for gloves, no hands are not.")]
    public async Task GlovesNeedAHand()
    {
        await SetUpPatient();

        EntityUid gloves = default;
        await Server.WaitAssertion(() =>
        {
            gloves = SSpawnAtPosition("ClothingHandsGlovesLatex", TestMap!.GridCoords);
            Assert.That(_detach.Detach(Organ("HandLeft")), Is.Not.Null);
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_inventory.CanEquip(_patient, gloves, "gloves", out _), "one hand cannot wear gloves");
            Assert.That(_detach.Detach(Organ("HandRight")), Is.Not.Null);
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_inventory.CanEquip(_patient, gloves, "gloves", out _), Is.False, "gloves go on without hands");
            Assert.That(_standing.IsDown(_patient), Is.False, "losing hands knocked the patient down");
        });
    }

    private async Task SetUpPatient()
    {
        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var grid = TestMap!.Grid.Owner;
            _gravity.EnableGravity(grid, SEntMan.EnsureComponent<GravityComponent>(grid));

            _patient = SSpawnAtPosition("MobHuman", TestMap!.GridCoords);

            // The test map has no air
            SEntMan.RemoveComponent<BarotraumaComponent>(_patient);
            SEntMan.RemoveComponent<RespiratorComponent>(_patient);

            _torso = Organ("Torso");
        });

        await RunTicksSync(5);
    }

    private EntityUid Organ(string category)
    {
        return _body.EnumerateOrgans<OrganComponent>((_patient, null))
            .Single(o => o.Comp1.Category?.Id == category)
            .Owner;
    }

    /// <summary>Returns a severed limb and whatever is on it to the patient.</summary>
    private void PutBack(EntityUid limb)
    {
        var children = _relation.AllChildren(limb).Select(child => child.Owner).ToList();
        Assert.That(_container.TryGetContainer(_patient, BodyComponent.ContainerID, out var container));
        Assert.That(_container.Insert(limb, container!, force: true));
        _relation.Relate(_torso, limb);

        foreach (var child in children)
        {
            Assert.That(_container.Insert(child, container!, force: true));
        }
    }

    private float Speed()
    {
        return SComp<MovementSpeedModifierComponent>(_patient).CurrentSprintSpeed;
    }

    private EntityUid? Worn(string slot)
    {
        return _inventory.TryGetSlotEntity(_patient, slot, out var item) ? item : null;
    }
}
