// #Cythisiax Added - lets a gun that isn't a real revolver (like the laser revolver) get revolver perks, fan the hammer and the luck crit bonus
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Weapons;

/// <summary>
/// Put on a gun that should be treated like a revolver for the revolver trait and luck bonuses.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CountsAsRevolverComponent : Component;
