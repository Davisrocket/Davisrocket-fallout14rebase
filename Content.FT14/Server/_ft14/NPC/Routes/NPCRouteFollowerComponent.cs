// #Cythisiax Added - a mob walking a path an admin clicked out for it
using Robust.Shared.Map;

namespace Content.Server._ft14.NPC.Routes;

/// <summary>
/// Added when an admin orders an AI mob somewhere. The mob walks each spot in turn whenever it has
/// nobody to fight, then holds at the last one and walks back to it if it gets pulled away.
/// </summary>
[RegisterComponent, Access(typeof(NPCRouteSystem))]
public sealed partial class NPCRouteFollowerComponent : Component
{
    /// <summary>
    /// The spots to walk to, in order.
    /// </summary>
    [ViewVariables]
    public List<EntityCoordinates> Waypoints = new();

    /// <summary>
    /// Which spot the mob is heading for right now.
    /// </summary>
    [ViewVariables]
    public int Index;

    /// <summary>
    /// True once the mob reached the last spot and is holding there.
    /// </summary>
    [ViewVariables]
    public bool Finished;

    /// <summary>
    /// What an admin told the mob to attack. It goes after this before anything else until it's down or gone.
    /// </summary>
    [ViewVariables]
    public EntityUid? AttackTarget;

    /// <summary>
    /// What an admin told the mob to follow. It keeps walking after this until told otherwise or it's gone.
    /// Fights still come first, so a follower that runs into enemies deals with them and then catches back up.
    /// </summary>
    [ViewVariables]
    public EntityUid? FollowTarget;

    /// <summary>
    /// How close in tiles a follower stays to what it's following.
    /// </summary>
    [DataField]
    public float FollowRange = 2f;

    /// <summary>
    /// How close in tiles the mob has to get before a spot counts as reached.
    /// Kept a bit loose so a group crowding the same spot still moves on.
    /// </summary>
    [DataField]
    public float ArriveRange = 1.5f;

    /// <summary>
    /// When on the mob stays awake while it still has somewhere to walk, even with no players near,
    /// so it really gets where it was sent. Once it holds at the end it can doze off like normal.
    /// </summary>
    [DataField]
    public bool KeepAwake = true;
}
