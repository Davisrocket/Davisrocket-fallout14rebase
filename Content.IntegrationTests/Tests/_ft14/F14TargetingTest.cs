// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._ft14.Medical.Targeting;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Medical.Targeting;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ft14;

public sealed class F14TargetingTest : GameTest
{
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";
    private static readonly ProtoId<DamageTypePrototype> Slash = "Slash";

    private const string LeftHand = "left";

    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private DamageableSystem _damageable = default!;
    [SidedDependency(Side.Server)] private F14LimbDamageSystem _limbs = default!;
    [SidedDependency(Side.Server)] private SharedHandsSystem _hands = default!;

    private EntityUid _attacker;
    private EntityUid _victim;
    private EntityUid _arm;
    private EntityUid _torso;

    [Test]
    [Description("An aimed punch hurts that arm and the body takes exactly what it would without limbs.")]
    public async Task AimedPunchHurtsArmOnly()
    {
        await SetUpFight();

        await Server.WaitAssertion(() =>
        {
            var control = SSpawnAtPosition("MobHuman", TestMap!.GridCoords);
            SEntMan.RemoveComponent<F14TargetingComponent>(control);

            Hit(_victim, Blunt, 5);
            Hit(control, Blunt, 5);

            var taken = BodyDamage(_victim);
            Assert.That(taken, Is.GreaterThan(FixedPoint2.Zero));
            Assert.That(taken, Is.EqualTo(BodyDamage(control)), "limbs changed what the body takes");
            Assert.That(_limbs.GetLimbDamage(_arm).Float(), Is.EqualTo(taken.Float() * 0.56f).Within(0.02f));
            Assert.That(_limbs.GetLimbDamage(_torso), Is.EqualTo(FixedPoint2.Zero));
        });
    }

    [Test]
    [Description("Enough damage stops an arm, more takes it off.")]
    public async Task ArmIsDisabledThenSevered()
    {
        await SetUpFight();

        await Server.WaitAssertion(() =>
        {
            Assert.That(_hands.TryGetHand((_victim, null), LeftHand, out _));
            Hit(_victim, Slash, 110);
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<F14LimbDisabledComponent>(_arm), "arm still works");
            Assert.That(_hands.TryGetHand((_victim, null), LeftHand, out _), Is.False, "hand still works");
            Assert.That(Status(F14TargetZone.ArmLeft), Is.EqualTo(F14LimbIntegrity.Disabled));
            Assert.That(SComp<OrganComponent>(_arm).Body, Is.EqualTo(_victim), "arm came off early");

            Hit(_victim, Slash, 70);
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<OrganComponent>(_arm).Body, Is.Not.EqualTo(_victim), "arm still attached");
            Assert.That(Status(F14TargetZone.ArmLeft), Is.EqualTo(F14LimbIntegrity.Severed));
            Assert.That(Status(F14TargetZone.HandLeft), Is.EqualTo(F14LimbIntegrity.Severed));
            Assert.That(_limbs.GetLimbDamage(_arm), Is.GreaterThan(FixedPoint2.New(150)));
        });
    }

    [Test]
    [Description("Healing the body heals the limb.")]
    public async Task HealingClearsLimb()
    {
        await SetUpFight();

        await Server.WaitAssertion(() =>
        {
            Hit(_victim, Slash, 110);
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Hit(_victim, Slash, -200);
            Assert.That(BodyDamage(_victim), Is.EqualTo(FixedPoint2.Zero));
            Assert.That(_limbs.GetLimbDamage(_arm), Is.EqualTo(FixedPoint2.Zero));
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<F14LimbDisabledComponent>(_arm), Is.False);
            Assert.That(_hands.TryGetHand((_victim, null), LeftHand, out _), "hand did not come back");
            Assert.That(Status(F14TargetZone.ArmLeft), Is.EqualTo(F14LimbIntegrity.Healthy));
        });
    }

    [Test]
    [Description("With the cvar off limbs take nothing and nothing comes off.")]
    public async Task DisabledByCvar()
    {
        await OverrideCVar(Side.Server, F14TargetingCVars.LimbDamageEnabled, false);
        await SetUpFight();

        await Server.WaitAssertion(() =>
        {
            Hit(_victim, Slash, 190);
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_limbs.GetLimbDamage(_arm), Is.EqualTo(FixedPoint2.Zero));
            Assert.That(SComp<OrganComponent>(_arm).Body, Is.EqualTo(_victim));
            Assert.That(_hands.TryGetHand((_victim, null), LeftHand, out _));
        });
    }

    private async Task SetUpFight()
    {
        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coords = TestMap!.GridCoords;
            _attacker = SSpawnAtPosition("MobHuman", coords);
            _victim = SSpawnAtPosition("MobHuman", coords);

            // The test map has no air, which would keep hurting every limb
            SEntMan.RemoveComponent<BarotraumaComponent>(_victim);
            SEntMan.RemoveComponent<RespiratorComponent>(_victim);

            Assert.That(SEntMan.HasComponent<F14TargetingComponent>(_victim), "humans have no limb targeting");
            SComp<F14TargetingComponent>(_attacker).Zone = F14TargetZone.ArmLeft;

            _arm = Organ("ArmLeft");
            _torso = Organ("Torso");
        });

        await RunTicksSync(5);
    }

    private void Hit(EntityUid target, ProtoId<DamageTypePrototype> type, int amount)
    {
        var damage = new DamageSpecifier();
        damage.DamageDict.Add(type, amount);
        _damageable.TryChangeDamage(target, damage, ignoreResistances: true, origin: _attacker);
    }

    private FixedPoint2 BodyDamage(EntityUid uid)
    {
#pragma warning disable CS0618 // The test compares exact totals.
        return _damageable.GetTotalDamage(uid);
#pragma warning restore CS0618
    }

    private F14LimbIntegrity Status(F14TargetZone zone)
    {
        return SComp<F14TargetingComponent>(_victim).Status[zone];
    }

    private EntityUid Organ(string category)
    {
        Assert.That(_body.TryGetOrgansWithComponent<OrganComponent>(_victim, out var organs));
        return organs!.Single(o => o.Comp.Category?.Id == category).Owner;
    }
}
