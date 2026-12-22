// #Cythisiax Added - wide swings cost stamina, as on the old server
namespace Content.Shared.Weapons.Melee;

public sealed partial class MeleeWeaponComponent
{
    /// <summary>
    /// Stamina the attacker spends on each wide swing with this weapon.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float HeavyStaminaCost = 2.5f;
}
