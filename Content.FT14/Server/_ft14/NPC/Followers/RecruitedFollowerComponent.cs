// #Cythisiax Added - ported from fork Content.Server/NPC/Components/RecruitedFollowerComponent.cs
using Content.Shared._ft14.NPC;

namespace Content.Server._ft14.NPC.Followers;

/// <summary>
/// An NPC that has been recruited and takes follower orders from <see cref="Commander"/>.
/// </summary>
[RegisterComponent]
public sealed partial class RecruitedFollowerComponent : Component
{
    [DataField]
    public EntityUid Commander;

    /// <summary>
    /// The HTN root the NPC ran before it was recruited, restored when it is dismissed.
    /// </summary>
    [DataField]
    public string OriginalRootTask = string.Empty;

    [DataField]
    public FollowerOrderType Order = FollowerOrderType.Follow;

    public float NoPathAccumulator;

    /// <summary>
    /// How long the follower may fail to path to its commander before it gives up and holds position.
    /// </summary>
    [DataField]
    public float NoPathTimeoutSeconds = 15f;

    public bool WasAutoHeld;

    /// <summary>
    /// The NavSmash blackboard value from before recruiting, restored when the NPC is dismissed.
    /// </summary>
    public bool? OriginalNavSmash; // #Cythisiax Added
}

/// <summary>
/// Added to a freshly spawned pet to recruit it to <see cref="Commander"/> on startup, then removed.
/// </summary>
[RegisterComponent]
public sealed partial class FollowerAutoRecruitComponent : Component
{
    [DataField]
    public EntityUid Commander;
}
