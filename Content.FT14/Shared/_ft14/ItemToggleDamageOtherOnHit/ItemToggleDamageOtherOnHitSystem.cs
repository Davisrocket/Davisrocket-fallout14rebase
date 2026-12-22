using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Item.ItemToggle.Components;

namespace Content.Shared._ft14.ItemToggleDamageOtherOnHit;

public sealed partial class ItemToggleDamageOtherOnHitSystem : EntitySystem
{
    // Wizden's DamageOtherOnHitComponent is write-restricted to its own system: go through its setter
    [Dependency] private SharedDamageOtherOnHitSystem _damageOtherOnHit = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ItemToggleDamageOtherOnHitComponent, ItemToggledEvent>(OnToggled);
    }

    private void OnToggled(Entity<ItemToggleDamageOtherOnHitComponent> ent, ref ItemToggledEvent args)
    {
        if (!TryComp<DamageOtherOnHitComponent>(ent, out var damageOtherOnHit))
            return;

        var comp = ent.Comp;
        if (args.Activated)
        {
            // Remember the resting values once so they can be restored on deactivation.
            comp.DeactivatedDamage ??= new DamageSpecifier(damageOtherOnHit.Damage);
            comp.DeactivatedStaminaCost ??= damageOtherOnHit.StaminaCost;
            comp.DeactivatedSoundHit ??= damageOtherOnHit.SoundHit;

            var activatedDamage = comp.ActivatedDamage;
            if (activatedDamage == null && TryComp<ItemToggleMeleeWeaponComponent>(ent, out var toggleMelee))
                activatedDamage = toggleMelee.ActivatedDamage;

            _damageOtherOnHit.SetThrowStats(damageOtherOnHit,
                activatedDamage != null ? new DamageSpecifier(activatedDamage) : damageOtherOnHit.Damage,
                comp.ActivatedStaminaCost ?? damageOtherOnHit.StaminaCost,
                comp.ActivatedSoundHit ?? damageOtherOnHit.SoundHit);
        }
        else
        {
            _damageOtherOnHit.SetThrowStats(damageOtherOnHit,
                comp.DeactivatedDamage ?? damageOtherOnHit.Damage,
                comp.DeactivatedStaminaCost ?? damageOtherOnHit.StaminaCost,
                comp.DeactivatedSoundHit);
        }
    }
}
