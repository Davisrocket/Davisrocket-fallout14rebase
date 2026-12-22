// #Cythisiax Added - settings for CasingPhysicsOptSystem.
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Server._ft14.Weapons.Guns;

[CVarDefs]
public sealed class CasingCVars : CVars
{
    /// <summary>
    /// How many spent casings can lie on the ground across the whole server. When another lands the oldest one is deleted.
    /// Zero or less turns the cap off.
    /// </summary>
    public static readonly CVarDef<int> MaxSpentCasings =
        CVarDef.Create("f14.casings.max_spent", 150, CVar.SERVERONLY);
}
