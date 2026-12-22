// #Cythisiax Added - Wrenching the train's engine back to life after it breaks down on the train ride.
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Train;

/// <summary>
/// Done once someone finishes working on the train's engine hatch with a wrench.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class TrainEngineRepairDoAfterEvent : SimpleDoAfterEvent;
