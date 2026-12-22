using Robust.Shared.Prototypes;

namespace Content.Server.NPC.HTN;

/// <summary>
/// Represents a network of multiple tasks. This gets expanded out to its relevant nodes.
/// </summary>
[Prototype("htnCompound")]
public sealed partial class HTNCompoundPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = string.Empty;

    [DataField("branches", required: true)]
    public List<HTNBranch> Branches = new();

    /// <summary>
    /// Exclude this compound task from the CompoundRecursion integration test.
    /// </summary>
    [DataField]
    public bool AllowRecursion = false;

    // #Cythisiax Added - Fallout14 follower orders: the compound a recruited follower runs when told to follow / stay
    // passive / stay neutral. Data only until the fork's follower system (NPCSystem.Followers) is ported.
    [DataField]
    public string? FollowerFollow;

    [DataField]
    public string? FollowerPassive;

    [DataField]
    public string? FollowerNeutral;
}
