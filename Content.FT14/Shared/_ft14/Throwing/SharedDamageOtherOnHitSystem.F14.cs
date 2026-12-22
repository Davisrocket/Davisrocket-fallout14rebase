// #Cythisiax Added - moved out of Wizden's SharedDamageOtherOnHitSystem.cs unchanged
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Events;

namespace Content.Shared.Damage.Systems;

public abstract partial class SharedDamageOtherOnHitSystem
{
    // #Cythisiax Added - fork (EE) behaviour: no thrown damage set means the item's melee damage is used
    private void OnStartup(Entity<DamageOtherOnHitComponent> ent, ref ComponentStartup args)
    {
        if (!ent.Comp.Damage.Empty)
            return;

        if (TryComp<Content.Shared.Weapons.Melee.MeleeWeaponComponent>(ent, out var melee))
            ent.Comp.Damage = new DamageSpecifier(melee.Damage);
    }

    // #Cythisiax Added - lets fork toggles (ItemToggleDamageOtherOnHit) swap thrown damage, stamina cost and hit sound;
    // the component's Access only allows this system to write them
    public void SetThrowStats(DamageOtherOnHitComponent comp, DamageSpecifier damage, float staminaCost, Robust.Shared.Audio.SoundSpecifier? soundHit)
    {
        comp.Damage = damage;
        comp.StaminaCost = staminaCost;
        comp.SoundHit = soundHit;
    }
}
