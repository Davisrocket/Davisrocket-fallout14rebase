// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUZLevelPredictedProjectileVisualOffsetComponent.cs @ 6b9050983c; see ATTRIBUTION.md
using System.Numerics;

namespace Content.Shared._ft14.ZLevels.Core.Components;

[RegisterComponent]
public sealed partial class CMUZLevelPredictedProjectileVisualOffsetComponent : Component
{
    public Vector2 Offset;

    public Vector2? OriginalOffset;

    public Vector2 AppliedOffset;
}
