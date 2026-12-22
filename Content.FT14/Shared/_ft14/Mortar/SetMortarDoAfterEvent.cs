using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Mortar;

[Serializable, NetSerializable]
public sealed partial class SetMortarDoAfterEvent : SimpleDoAfterEvent
{
    public readonly Vector2i TargetTile; // #Cythisiax Fixed - Target hides DoAfterEvent.Target (CS0108)
    public readonly Vector2i Dial;

    public SetMortarDoAfterEvent(Vector2i target, Vector2i dial)
    {
        TargetTile = target;
        Dial = dial;
    }
}
