using Content.Shared.Trigger.Systems;

namespace Content.Server._ft14.Hawkins;

/// <summary>
/// Adds a short-ranged anti-materiel hit when a Hawkins device is triggered.
/// The normal Explosive component remains responsible for blast damage.
/// </summary>
[RegisterComponent]
public sealed partial class HawkinsShapedChargeComponent : Component
{
    /// <summary>Radius in which armor or a vehicle receives the focused hit.</summary>
    [DataField]
    public float Range = 1.25f;

    /// <summary>Integrity damage applied directly to a worn power-armor item.</summary>
    [DataField]
    public float ArmorDamage = 150f;

    /// <summary>Structural damage applied directly to a vehicle.</summary>
    [DataField]
    public float VehicleDamage = 150f;

    // #Cythisiax Added - Wizden's LandMine has no HeavyTargetsOnly; this restricts the pressure plate to vehicles
    // and power-armor wearers (the fork kept this flag on LandMineComponent).
    /// <summary>
    /// Restricts pressure activation to vehicles and characters currently wearing power armor.
    /// This is intentionally explicit rather than mass-based: carried inventories and physics
    /// mass are not reliable measures of whether a target is an armored vehicle.
    /// </summary>
    [DataField]
    public bool HeavyTargetsOnly = true;

    // #Cythisiax Added - Wizden triggers carry keys; only these keys fire the focused hit (same keys as ExplodeOnTrigger).
    /// <summary>The trigger keys that fire the focused hit.</summary>
    [DataField]
    public HashSet<string> KeysIn = new() { TriggerSystem.DefaultTriggerKey };

    /// <summary>Set once the focused hit has fired so a second trigger (step plus power-armor move check) can't repeat it.</summary>
    [ViewVariables]
    public bool Fired;
}
