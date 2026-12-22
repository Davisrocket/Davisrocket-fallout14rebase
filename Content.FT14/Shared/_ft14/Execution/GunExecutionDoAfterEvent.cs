using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Execution;

// #Cythisiax Added - own DoAfter event so a gun that also carries Wizden's ExecutionComponent (melee execution) never
// runs both handlers off Wizden's ExecutionDoAfterEvent.
/// <summary>
/// Raised on the gun when the point-blank gun execution DoAfter ends.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class GunExecutionDoAfterEvent : SimpleDoAfterEvent;
