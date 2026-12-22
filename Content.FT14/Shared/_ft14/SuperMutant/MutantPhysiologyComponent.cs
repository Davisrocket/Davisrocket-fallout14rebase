// #Cythisiax Added - the mutant rebalance numbers all live here so they can be tuned in yaml
namespace Content.Shared._ft14.SuperMutant;

/// <summary>
/// Sits on player super mutants and nightkin. Holds the body rules from the mutant rebalance,
/// like how hard they hit, how fast they throw, how much chems do for them and how their guns spread.
/// </summary>
[RegisterComponent]
public sealed partial class MutantPhysiologyComponent : Component
{
    /// <summary>
    /// Every bit of melee damage gets multiplied by this, fists included.
    /// </summary>
    [DataField]
    public float MeleeMultiplier = 1.5f;

    /// <summary>
    /// Extra multiplier only for the Structural part of a melee hit, on top of the normal one.
    /// 1.5 here and 1.5 above means walls take 2.25 times.
    /// </summary>
    [DataField]
    public float StructuralMultiplier = 1.5f;

    /// <summary>
    /// Extra damage a mutant melee hit does to someone in power armour.
    /// </summary>
    [DataField]
    public float PowerArmorMultiplier = 1.5f;

    /// <summary>
    /// Thrown things hit this much harder when a mutant throws them.
    /// </summary>
    [DataField]
    public float ThrownDamageMultiplier = 1.5f;

    /// <summary>
    /// Thrown things fly this much faster when a mutant throws them.
    /// </summary>
    [DataField]
    public float ThrowSpeedMultiplier = 1.25f;

    /// <summary>
    /// How strong medicine, drugs and poison are on a mutant. 0.75 means a quarter weaker.
    /// </summary>
    [DataField]
    public float ChemicalMultiplier = 0.75f;

    /// <summary>
    /// The reagent groups that get weakened. Food, drink and alcohol are left alone.
    /// #Cythisiax Edited - Wizden has no metabolism groups, so these are reagent prototype groups now (fork Medicine/Poison/Narcotic metabolisms)
    /// </summary>
    [DataField]
    public HashSet<string> ChemicalGroups = new() { "Medicine", "Toxins", "Narcotics", "Chems" }; // Chems = Fallout drugs and stimpaks

    /// <summary>
    /// Multiplies the gun's starting and biggest spread. Above 1 makes them a bit less accurate.
    /// </summary>
    [DataField]
    public float BaseSpreadMultiplier = 1.25f;

    /// <summary>
    /// Multiplies how much the spread grows with each shot. Small numbers mean the recoil barely moves them.
    /// </summary>
    [DataField]
    public float SpreadGrowthMultiplier = 0.10f;
}
