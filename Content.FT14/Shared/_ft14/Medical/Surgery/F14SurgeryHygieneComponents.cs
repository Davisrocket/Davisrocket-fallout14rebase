// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Medical.Surgery;

/// <summary>How dirty a tool or glove is from being used in surgery. Above 50 starts causing sepsis.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class F14SurgeryDirtinessComponent : Component
{
    [DataField, AutoNetworkedField]
    public FixedPoint2 Dirtiness = 0.0;
}

/// <summary>Patient DNA left on a tool or glove.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class F14SurgeryCrossContaminationComponent : Component
{
    [DataField, AutoNetworkedField]
    public HashSet<string> DNAs = new();
}

/// <summary>An item that can clean surgical dirt and DNA off things.</summary>
[RegisterComponent]
public sealed partial class F14SurgeryCleansDirtComponent : Component
{
    /// <summary>Seconds per go, before Intelligence.</summary>
    [DataField]
    public float CleanDelay = 4f;

    [DataField]
    public FixedPoint2 DirtAmount = 5.0;

    /// <summary>How many DNAs are removed per go.</summary>
    [DataField]
    public int DnaAmount = 1;
}

/// <summary>A patient who can get sepsis from dirty tools and gloves.</summary>
[RegisterComponent]
public sealed partial class F14SurgeryContaminableComponent : Component
{
    /// <summary>Dirtiness added for every DNA on the tools that is not the patient's.</summary>
    [DataField]
    public FixedPoint2 CrossContaminationDirtinessLevel = 60.0;

    /// <summary>Damage is dealt from this dirtiness up.</summary>
    [DataField]
    public FixedPoint2 DirtinessThreshold = 50.0;

    [DataField]
    public ProtoId<DamageTypePrototype> SepsisDamageType = "Poison";

    [DataField]
    public FixedPoint2 BaseDamage = 1.0;

    /// <summary>The excess over the threshold is squared and divided by this.</summary>
    [DataField]
    public FixedPoint2 InverseDamageCoefficient = 250.0;

    /// <summary>Most damage a single step can deal.</summary>
    [DataField]
    public FixedPoint2 ToxinStepLimit = 15.0;
}

[Serializable, NetSerializable]
public sealed partial class F14SurgeryCleanDirtDoAfterEvent : SimpleDoAfterEvent;
