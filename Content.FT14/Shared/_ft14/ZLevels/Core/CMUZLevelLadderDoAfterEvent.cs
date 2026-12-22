// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/CMUZLevelLadderDoAfterEvent.cs @ 6b9050983c; see ATTRIBUTION.md
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.ZLevels.Core;

[Serializable, NetSerializable]
public sealed partial class CMUZLevelLadderDoAfterEvent : SimpleDoAfterEvent
{
    public CMUZLevelLadderDoAfterEvent()
    {
    }

    public CMUZLevelLadderDoAfterEvent(int offset)
    {
        Offset = offset;
    }

    public int Offset { get; set; }
}

[Serializable, NetSerializable]
public sealed partial class CMUZLevelLadderThrowDoAfterEvent : SimpleDoAfterEvent
{
    public CMUZLevelLadderThrowDoAfterEvent()
    {
    }

    public CMUZLevelLadderThrowDoAfterEvent(int offset)
    {
        Offset = offset;
    }

    public int Offset { get; set; }
}
