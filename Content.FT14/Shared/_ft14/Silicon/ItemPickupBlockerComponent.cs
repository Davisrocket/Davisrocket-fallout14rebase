// #Cythisiax Added - ported from fork (replaces RobotWeaponPickupBlacklist)
using Content.Shared.Whitelist;

namespace Content.Shared._ft14.Silicon;

/// <summary>
/// Prevents entities from picking up items based on a blacklist and/or whitelist
/// </summary>
[RegisterComponent]
public sealed partial class ItemPickupBlockerComponent : Component
{
    /// <summary>
    /// Entities in blacklist cancel pick-up attempts
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Entities in whitelist allow pick-up attempts
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public bool WhitelistDefault = true;
    /// <summary>
    /// A whitelist can override the result of a blacklist
    /// </summary>
    [DataField]
    public bool WhitelistOverridesBlacklist = false;

}
