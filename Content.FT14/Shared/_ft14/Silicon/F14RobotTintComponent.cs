// #Cythisiax Added - Robot bodies have no organs to carry the profile colour, so it is kept here (issue 102).
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Silicon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class F14RobotTintComponent : Component
{
    /// <summary>The colour from the character profile, null when no profile was applied.</summary>
    [DataField, AutoNetworkedField]
    public Color? SkinColor;
}

/// <summary>Raised on the robot when a profile gives it a colour, so the client can redraw at once.</summary>
[ByRefEvent]
public readonly record struct F14RobotTintChangedEvent;
