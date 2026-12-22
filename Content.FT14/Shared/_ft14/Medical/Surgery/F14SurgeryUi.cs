// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Medical.Surgery;

[Serializable, NetSerializable]
public enum F14SurgeryUiKey : byte
{
    Key,
}

/// <summary>One surgery on one part, as the server sees it.</summary>
[Serializable, NetSerializable]
public sealed class F14SurgeryOption(ProtoId<F14SurgeryPrototype> surgery, int nextStep, bool requirementMet, bool listed)
{
    public readonly ProtoId<F14SurgeryPrototype> Surgery = surgery;

    /// <summary>Index of the next step to do. Equal to the step count when all steps are done.</summary>
    public readonly int NextStep = nextStep;

    public readonly bool RequirementMet = requirementMet;

    /// <summary>False when it is only here because a listed surgery requires it.</summary>
    public readonly bool Listed = listed;
}

/// <summary>A body part that has at least one surgery to offer.</summary>
[Serializable, NetSerializable]
public sealed class F14SurgeryPartEntry(NetEntity part, string name, List<F14SurgeryOption> options)
{
    public readonly NetEntity Part = part;
    public readonly string Name = name;
    public readonly List<F14SurgeryOption> Options = options;
}

/// <summary>Everything the window shows. Parts come sorted head to toe.</summary>
[Serializable, NetSerializable]
public sealed class F14SurgeryBuiState(List<F14SurgeryPartEntry> parts) : BoundUserInterfaceState
{
    public readonly List<F14SurgeryPartEntry> Parts = parts;
}

[Serializable, NetSerializable]
public sealed class F14SurgeryStepChosenMessage(
    NetEntity part,
    ProtoId<F14SurgeryPrototype> surgery,
    ProtoId<F14SurgeryStepPrototype> step) : BoundUserInterfaceMessage
{
    public readonly NetEntity Part = part;
    public readonly ProtoId<F14SurgeryPrototype> Surgery = surgery;
    public readonly ProtoId<F14SurgeryStepPrototype> Step = step;
}

[Serializable, NetSerializable]
public sealed partial class F14SurgeryDoAfterEvent : SimpleDoAfterEvent
{
    [DataField]
    public NetEntity Part;

    [DataField]
    public ProtoId<F14SurgeryPrototype> Surgery;

    [DataField]
    public ProtoId<F14SurgeryStepPrototype> Step;
}
