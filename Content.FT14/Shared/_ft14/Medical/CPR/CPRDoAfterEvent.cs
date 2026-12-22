// #Cythisiax Added - ported from fork Content.Shared/Medical/CPRDoAfterEvent.cs
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Medical.CPR;

[Serializable, NetSerializable]
public sealed partial class CPRDoAfterEvent : SimpleDoAfterEvent;
