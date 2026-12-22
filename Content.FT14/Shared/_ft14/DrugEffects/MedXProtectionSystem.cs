// #Misfits Change /Add:/ Shared system that turns the Med-X status effect into real damage reduction.
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.DrugEffects;

/// <summary>
///     Applies a temporary damage protection modifier while the status component exists.
/// </summary>
public sealed partial class MedXProtectionSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    public override void Initialize()
    {
        base.Initialize();

        // #Cythisiax Edited - the fork's DamageProtectionBuffComponent does not exist on Wizden, so the modifier is
        // applied straight from the DamageModifyEvent while the status component is on the entity. The old status
        // effect system removes the component when the effect times out, which ends the protection.
        SubscribeLocalEvent<MedXProtectionComponent, DamageModifyEvent>(OnDamageModify);
    }

    private void OnDamageModify(Entity<MedXProtectionComponent> ent, ref DamageModifyEvent args)
    {
        if (!_prototypeManager.TryIndex(ent.Comp.Modifier, out var modifier))
            return;

        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, modifier);
    }
}
