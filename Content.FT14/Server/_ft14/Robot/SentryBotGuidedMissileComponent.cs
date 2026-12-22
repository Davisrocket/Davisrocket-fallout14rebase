// #Cythisiax Added - makes a Sentry Bot missile blow up where it was aimed instead of flying on forever

using System.Numerics;
using Robust.Shared.Map;

namespace Content.Server._ft14.Robot;

/// <summary>
/// Put on a missile when it is fired. Once it has flown as far as the aimed spot it detonates there,
/// even if it never hit anything on the way.
/// </summary>
[RegisterComponent]
public sealed partial class SentryBotGuidedMissileComponent : Component
{
    /// <summary>
    /// The map the missile was fired on.
    /// </summary>
    [ViewVariables]
    public MapId Map;

    /// <summary>
    /// Where the missile left the launcher.
    /// </summary>
    [ViewVariables]
    public Vector2 Start;

    /// <summary>
    /// How far the missile flies before it goes off.
    /// </summary>
    [ViewVariables]
    public float Distance;

    // #Cythisiax Added - the direction the missile was aimed in, the sway swings around this line
    [ViewVariables]
    public Vector2 Heading;

    // #Cythisiax Added - how fast the missile flies, the sway keeps this speed steady
    [ViewVariables]
    public float Speed;

    // #Cythisiax Added - random starting point of the sway so missiles do not wobble in step
    [ViewVariables]
    public float SwayPhase;
}
