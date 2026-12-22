// #Cythisiax Added - client side of the fork gun handling modifier, ordered after Wizden's client WieldableSystem
using Content.Client.Wieldable;
using Content.Shared._ft14.Nightkin;

namespace Content.Client._ft14.Nightkin;

public sealed class GunHandlingModifierSystem : SharedGunHandlingModifierSystem
{
    protected override Type WieldableSystemType => typeof(WieldableSystem);
}
