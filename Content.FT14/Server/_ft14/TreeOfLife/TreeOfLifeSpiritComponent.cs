using Content.Shared.Damage;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.TreeOfLife;

/// <summary>
///     #Cythisiax Added - a staff only role. An admin, or the tribe's own faction rep from Discord, takes over
///     the mapped Tree of Life itself and gets a handful of spirit powers. Anything they say out loud reaches
///     every living tribe member. They step back out with the Leave the Tree power, no aghost needed.
/// </summary>
[RegisterComponent]
public sealed partial class TreeOfLifeSpiritComponent : Component
{
    [DataField]
    public List<EntProtoId> Actions = new()
    {
        "ActionTreeOfLifeCommune",
        "ActionTreeOfLifeBless",
        "ActionTreeOfLifeEntangle",
        "ActionTreeOfLifeBloom",
        "ActionTreeOfLifeCallBeast",
        "ActionTreeOfLifeDemandOffering",
        "ActionTreeOfLifeLeave", // #Cythisiax Added - reps have no aghost, so this is how they get out
    };

    // #Cythisiax Added - a Discord rep for this department can become the tree, the Willowers rep covers Tribe
    [DataField]
    public ProtoId<DepartmentPrototype> RepDepartment = "Tribe";

    // #Cythisiax Added - the body they were in before, so leaving puts them back in it
    [ViewVariables]
    public EntityUid? PreviousBody;

    [ViewVariables]
    public List<EntityUid> ActionEntities = new();

    [DataField]
    public DamageSpecifier BlessHealing = new();

    [DataField]
    public float BlessSpeedBonus = 0.15f;

    [DataField]
    public TimeSpan BlessSpeedDuration = TimeSpan.FromSeconds(60);

    [DataField]
    public TimeSpan EntangleDuration = TimeSpan.FromSeconds(8);

    [DataField]
    public float EntangleSpeed = 0.35f;

    [DataField]
    public EntProtoId BloomItem = "TreeOfLifeHealingRoot";

    [DataField]
    public int BloomCount = 2;
}
