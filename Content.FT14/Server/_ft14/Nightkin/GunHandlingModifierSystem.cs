// #Cythisiax Added - server side of the fork gun handling modifier, ordered after Wizden's server WieldableSystem
using Content.Server.Wieldable;
using Content.Shared._ft14.Nightkin;

namespace Content.Server._ft14.Nightkin;

public sealed class GunHandlingModifierSystem : SharedGunHandlingModifierSystem
{
    protected override Type WieldableSystemType => typeof(WieldableSystem);
}
