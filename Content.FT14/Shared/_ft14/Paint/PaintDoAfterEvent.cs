// #Cythisiax Added - ported from fork Content.Shared/Paint/PaintDoAfterEvent.cs
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Paint;

[Serializable, NetSerializable]
public sealed partial class PaintDoAfterEvent : SimpleDoAfterEvent;
