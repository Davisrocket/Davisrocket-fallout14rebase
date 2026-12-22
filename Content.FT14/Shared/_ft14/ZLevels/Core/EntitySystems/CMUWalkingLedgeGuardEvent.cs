// SPDX-License-Identifier: AGPL-3.0-only
// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/EntitySystems/CMUWalkingLedgeGuardEvent.cs @ 6b9050983c; see ATTRIBUTION.md
using System.Numerics;

namespace Content.Shared._ft14.ZLevels.Core.EntitySystems;

/// <summary>
/// Raised before a walking mob's velocity is applied, so a ledge guard can clamp it at the edge of a
/// tile with no standable ground.
/// </summary>
[ByRefEvent]
public struct CMUWalkingLedgeGuardEvent
{
    public Vector2 Velocity;
    public float FrameTime;

    public CMUWalkingLedgeGuardEvent(Vector2 velocity, float frameTime)
    {
        Velocity = velocity;
        FrameTime = frameTime;
    }
}
