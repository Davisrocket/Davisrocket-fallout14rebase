// #Cythisiax Added - The fork's LoadoutFunction effects (LoadoutFiledStorage, LoadoutMakeFollower, LoadoutDeleteHelmet)
// as data on f14LoadoutGear. They hold no logic; F14LoadoutGearSystem (server) runs them when the player spawns.
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._ft14.Loadouts;

/// <summary>Something extra a loadout pick does when the player spawns.</summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class F14LoadoutFunction
{
}

/// <summary>The bag this loadout puts on gets the role's starting-gear back storage, like the bag it replaces.</summary>
public sealed partial class F14LoadoutFiledStorage : F14LoadoutFunction
{
}

/// <summary>The spawned creature follows the player.</summary>
public sealed partial class F14LoadoutMakeFollower : F14LoadoutFunction
{
}

/// <summary>Removes the helmet the player is wearing.</summary>
public sealed partial class F14LoadoutDeleteHelmet : F14LoadoutFunction
{
}
