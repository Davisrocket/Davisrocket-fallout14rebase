// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUZVisualFollowerComponent.cs @ 6b9050983c; see ATTRIBUTION.md
using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ZLevels.Core.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class CMUZVisualFollowerComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Target;

    public Vector2? OriginalOffset;

    public Vector2 AppliedOffset;
}
