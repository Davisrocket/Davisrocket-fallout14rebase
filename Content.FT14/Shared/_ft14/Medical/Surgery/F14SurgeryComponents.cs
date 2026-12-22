// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Robust.Shared.Audio;

namespace Content.Shared._ft14.Medical.Surgery;

/// <summary>Can be operated on. The surgery window is added to it by the server.</summary>
[RegisterComponent]
public sealed partial class F14SurgeryTargetComponent : Component
{
    [DataField]
    public bool CanOperate = true;
}

/// <summary>State of an operation on one body part or organ. Added when the first step is done.</summary>
[RegisterComponent]
public sealed partial class F14SurgeryPartComponent : Component
{
    [DataField]
    public F14SurgeryMarks Marks;
}

/// <summary>Remembers where an organ was cut out of, so only fresh organs from someone else heal.</summary>
[RegisterComponent]
public sealed partial class F14SurgeryOrganHistoryComponent : Component
{
    [DataField]
    public EntityUid? OriginalBody;

    /// <summary>Already gave its one-off healing.</summary>
    [DataField]
    public bool Used;
}

/// <summary>A surgical tool. See <see cref="F14SurgeryToolProfilePrototype"/> for items that are not ours.</summary>
[RegisterComponent]
public sealed partial class F14SurgeryToolComponent : Component
{
    /// <summary>What it can do, and how fast (1 is a proper tool, lower is slower).</summary>
    [DataField(required: true)]
    public Dictionary<F14SurgeryToolKind, float> Kinds = new();

    [DataField]
    public SoundSpecifier? StartSound;

    [DataField]
    public SoundSpecifier? EndSound;
}

/// <summary>A surgeon who never carries germs (Mr. Handy): no glove and mask rule, no soiled tools.</summary>
[RegisterComponent]
public sealed partial class F14SurgerySanitizedComponent : Component;

/// <summary>Puts whoever is strapped to it under anesthesia.</summary>
[RegisterComponent]
public sealed partial class F14AnesthesiaOnBuckleComponent : Component
{
    /// <summary>The patient was already under when they were strapped in, so unstrapping does not wake them.</summary>
    [DataField]
    public bool HadAnesthesia;
}

/// <summary>Under anesthesia: does not scream during surgery.</summary>
[RegisterComponent]
public sealed partial class F14AnesthesiaComponent : Component;

/// <summary>A brain that has been lobotomized. Stays with the brain wherever it goes.</summary>
[RegisterComponent]
public sealed partial class F14LobotomizedBrainComponent : Component;

/// <summary>A torso that has had something hidden in it, so the thing can be dropped if the torso is lost.</summary>
[RegisterComponent]
public sealed partial class F14SurgeryCavityComponent : Component;
