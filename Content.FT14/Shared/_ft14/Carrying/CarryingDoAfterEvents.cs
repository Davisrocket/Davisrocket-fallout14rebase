// #Cythisiax Added - ported from fork Content.Shared/Carrying/CarryDoAfterEvent.cs
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Carrying;

/// <summary>
/// Raised on the carried entity when the carrier finishes picking them up.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class CarryDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a carried entity when they successfully struggle free of their carrier.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class CarryEscapeDoAfterEvent : SimpleDoAfterEvent;
