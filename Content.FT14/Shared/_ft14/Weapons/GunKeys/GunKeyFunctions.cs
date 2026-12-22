// #Cythisiax Added - key functions for the gun keybinds. They live here and not in ContentKeyFunctions so the Wizden file stays untouched.
using Robust.Shared.Input;

namespace Content.Shared._ft14.Weapons.GunKeys;

[KeyFunctions] // #Cythisiax Fixed - without this attribute BoundKeyMap never registers the functions and keybinds.yml lookups crash
public static class GunKeyFunctions
{
    /// <summary>
    /// Pops the magazine out of the gun in the active hand. Default key J.
    /// </summary>
    public static readonly BoundKeyFunction EjectMagazine = "EjectMagazine";

    /// <summary>
    /// Opens or closes the bolt of the gun in the active hand. Default key L.
    /// </summary>
    public static readonly BoundKeyFunction ToggleBoltAction = "ToggleBoltAction";
}
