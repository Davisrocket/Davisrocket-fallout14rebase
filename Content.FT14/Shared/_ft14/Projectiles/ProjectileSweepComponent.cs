// #Cythisiax Added - remembers where a flying bullet was last tick so the line check knows where to start
using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Projectiles;

/// <summary>
/// Where this bullet was the last time the line check looked at it.
/// Only lives on the machine doing the check, it never gets sent over the network.
/// </summary>
[RegisterComponent]
public sealed partial class ProjectileSweepComponent : Component
{
    /// <summary>
    /// World position from last time, or null before the first look.
    /// </summary>
    [ViewVariables]
    public Vector2? LastPosition;

    /// <summary>
    /// Which map that last position was on. A bullet that changed maps starts over.
    /// </summary>
    [ViewVariables]
    public MapId LastMap = MapId.Nullspace;

    /// <summary>
    /// Which tick the last position was taken on. An old one gets thrown away.
    /// </summary>
    [ViewVariables]
    public GameTick LastTick = GameTick.Zero;

    /// <summary>
    /// The last thing the bullet got moved onto. Skipped next time, so a grazing miss can't trap the bullet in place.
    /// </summary>
    [ViewVariables]
    public EntityUid? LastNudged;
}
