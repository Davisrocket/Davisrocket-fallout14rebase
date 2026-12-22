// #Cythisiax Added - review 16: only one system may subscribe (MeleeWeaponComponent, GetMeleeDamageEvent); SharedMutantPhysiologySystem
// owns it and relays this onto the attacker so other FT14 systems (combat stim augment) can scale melee damage without a duplicate subscription.
namespace Content.Shared._ft14.Weapons;

/// <summary>
/// Raised by-ref on the attacker while their melee damage is computed. Handlers multiply <see cref="Multiplier"/>.
/// </summary>
[ByRefEvent]
public record struct UserMeleeDamageMultiplierEvent(EntityUid Weapon, EntityUid User)
{
    public float Multiplier = 1f;
}
