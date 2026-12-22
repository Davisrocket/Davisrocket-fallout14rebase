// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUZBeforeMovementEvent.cs @ 6b9050983c; see ATTRIBUTION.md
namespace Content.Shared._ft14.ZLevels.Core.Components;

/// <summary>
///     Raised before an active body's vertical simulation, allowing equipment to control its descent.
/// </summary>
[ByRefEvent]
public readonly record struct CMUZBeforeMovementEvent(float FrameTime);
