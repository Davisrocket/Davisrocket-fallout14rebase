// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUZLevelProjectileVisualOffsetComponent.cs @ 6b9050983c; see ATTRIBUTION.md
using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ZLevels.Core.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class CMUZLevelProjectileVisualOffsetComponent : Component
{
    [DataField, AutoNetworkedField]
    public Vector2 Offset;

    public Vector2? OriginalOffset;

    public Vector2 AppliedOffset;
}
