// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Robust.Shared.Input;

namespace Content.Shared._ft14.Input;

/// <summary>
/// Keys that pick the aimed zone. Shared so both sides number the functions alike. As live, none has a default key.
/// </summary>
[KeyFunctions]
public static class F14TargetingKeyFunctions
{
    public static readonly BoundKeyFunction TargetHead = "TargetHead";
    public static readonly BoundKeyFunction TargetTorso = "TargetTorso";
    public static readonly BoundKeyFunction TargetLeftArm = "TargetLeftArm";
    public static readonly BoundKeyFunction TargetLeftHand = "TargetLeftHand";
    public static readonly BoundKeyFunction TargetRightArm = "TargetRightArm";
    public static readonly BoundKeyFunction TargetRightHand = "TargetRightHand";
    public static readonly BoundKeyFunction TargetLeftLeg = "TargetLeftLeg";
    public static readonly BoundKeyFunction TargetLeftFoot = "TargetLeftFoot";
    public static readonly BoundKeyFunction TargetRightLeg = "TargetRightLeg";
    public static readonly BoundKeyFunction TargetRightFoot = "TargetRightFoot";

    /// <summary>All of the above, for the input context and the options menu.</summary>
    public static readonly BoundKeyFunction[] All =
    [
        TargetHead, TargetTorso, TargetLeftArm, TargetLeftHand, TargetRightArm, TargetRightHand, TargetLeftLeg,
        TargetLeftFoot, TargetRightLeg, TargetRightFoot,
    ];
}
