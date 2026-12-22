// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Silicon/StationAiCameraHackEvents.cs
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Silicon;

// [Changed by MisfitsCrew/Operator] Station AI action and do-after events for remotely hacking camera access.
public sealed partial class StationAiHackCameraActionEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class StationAiHackCameraDoAfterEvent : SimpleDoAfterEvent;
