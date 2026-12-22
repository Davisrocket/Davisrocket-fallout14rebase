// #Cythisiax Added - ported from fork Content.Server/_Misfits/Silicon/RobotEmpSystem.cs
using Content.Shared._ft14.C27;
using Content.Shared._ft14.Emp;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems; // #Cythisiax Added - Wizden DamageableSystem namespace
using Content.Shared.Emp; // #Cythisiax Edited - Wizden EmpPulseEvent is shared (fork: Content.Server.Emp)
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Silicon;

/// <summary>
/// Makes EMP pulses directly damage robot chassis in addition to draining their batteries.
/// C-27s are excluded because their species-specific system supplies its own EMP damage.
/// </summary>
public sealed partial class RobotEmpSystem : EntitySystem // #Cythisiax Edited - systems are partial (RA0049)
{
    private const float EmpShockDamage = 75f;

    private static readonly ProtoId<DamageTypePrototype> ShockDamage = "Shock";

    // #Cythisiax Edited - no readonly on [Dependency] fields (RA0051)
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BorgChassisComponent, EmpPulseEvent>(OnEmpPulse);
    }

    private void OnEmpPulse(Entity<BorgChassisComponent> ent, ref EmpPulseEvent args)
    {
        // Avoid stacking this generic robot damage with the C-27's configurable EMP response.
        if (HasComp<MisfitsC27Component>(ent.Owner))
            return;

        if (!_prototypes.TryIndex(ShockDamage, out var shockPrototype))
            return;

        // Chassis-wide EMP trauma is one damage packet, not one packet per body part.
        var damage = new DamageSpecifier(
            shockPrototype,
            EmpShockDamage * MisfitsEmpScaling.GetStrength(args.EnergyConsumption));
        // #Cythisiax Edited - Wizden nubody has no body-part damage flag (fork: doPartDamage: false), damage lands on the mob
        _damageable.TryChangeDamage(ent.Owner, damage, ignoreResistances: true, origin: null);

        args.Affected = true;
        _popup.PopupEntity(Loc.GetString("robot-emp-hit"), ent.Owner, ent.Owner, PopupType.LargeCaution);
    }
}
