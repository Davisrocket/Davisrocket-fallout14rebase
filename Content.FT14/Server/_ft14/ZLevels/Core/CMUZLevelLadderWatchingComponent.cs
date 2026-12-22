// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Server/ZLevels/Core/CMUZLevelLadderWatchingComponent.cs @ 6b9050983c; see ATTRIBUTION.md
namespace Content.Server._ft14.ZLevels.Core;

[RegisterComponent]
public sealed partial class CMUZLevelLadderWatchingComponent : Component
{
    public EntityUid? Ladder;
    public int Offset;
    public EntityUid? PeekTarget;
    public EntityUid? PreviousTarget;
    public int LookOffset;
}
