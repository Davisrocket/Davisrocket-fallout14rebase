// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared.Body;
using Content.Shared.Damage;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Medical.Surgery;

/// <summary>
/// What an item can do in an operation. Speeds per item come from <see cref="F14SurgeryToolComponent"/> or
/// <see cref="F14SurgeryToolProfilePrototype"/>.
/// </summary>
[Serializable, NetSerializable]
public enum F14SurgeryToolKind : byte
{
    Scalpel,
    Retractor,
    Hemostat,
    Drill,
    Cautery,
    BoneSaw,
    BoneSetter,
    BoneGel,
    Tending,
    Tweezers,
    /// <summary>The organ the surgery wants, held in hand.</summary>
    Organ,
    /// <summary>The severed or prosthetic limb the surgery wants, held in hand.</summary>
    Limb,
}

/// <summary>
/// How far a body part has been opened up. Kept on the part (or organ) entity by <see cref="F14SurgeryPartComponent"/>.
/// </summary>
[Flags, Serializable, NetSerializable]
public enum F14SurgeryMarks : ushort
{
    None = 0,
    Incision = 1 << 0,
    SkinRetracted = 1 << 1,
    BleedersClamped = 1 << 2,
    InternalBleedersClamped = 1 << 3,
    BonesSawed = 1 << 4,
    RibcageOpen = 1 << 5,
    PartSawed = 1 << 6,
    /// <summary>On a limb that was put on but not sealed yet.</summary>
    PartReattached = 1 << 7,
    /// <summary>On an organ that was put in but not sealed yet.</summary>
    OrganReattached = 1 << 8,
}

/// <summary>What finishing a step does besides changing marks.</summary>
[Serializable, NetSerializable]
public enum F14SurgeryAction : byte
{
    None,
    TendWounds,
    RemoveOrgan,
    InsertOrgan,
    SealOrgan,
    RemoveLimb,
    AttachLimb,
    SealLimb,
    InsertCavityItem,
    RemoveCavityItem,
    Lobotomize,
    MendBrain,
    /// <summary>Cuts out the Enclave charge, which has to be knocked out by an EMP first.</summary>
    RemoveEnclaveCharge,
}

/// <summary>
/// One operation that shows up in the surgery window for the parts it fits.
/// </summary>
[Prototype]
public sealed partial class F14SurgeryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>Lower goes first in the window.</summary>
    [DataField]
    public int Priority;

    /// <summary>Has to be complete on the same part before this one can start.</summary>
    [DataField]
    public ProtoId<F14SurgeryPrototype>? Requirement;

    [DataField(required: true)]
    public List<ProtoId<F14SurgeryStepPrototype>> Steps = new();

    /// <summary>The body parts this can be done on. Null means any external part.</summary>
    [DataField]
    public HashSet<ProtoId<OrganCategoryPrototype>>? Parts;

    /// <summary>Parts this can never be done on.</summary>
    [DataField]
    public HashSet<ProtoId<OrganCategoryPrototype>> ExcludedParts = new();

    /// <summary>The internal organ this works on.</summary>
    [DataField]
    public ProtoId<OrganCategoryPrototype>? Organ;

    /// <summary>
    /// False: <see cref="Organ"/> has to be there. True: it has to be missing, or put in and not sealed yet.
    /// </summary>
    [DataField]
    public bool OrganMissing;

    /// <summary>The limb this puts back. It has to be missing, or put on and not sealed yet.</summary>
    [DataField]
    public ProtoId<OrganCategoryPrototype>? MissingLimb;

    /// <summary>Only offered on a hurt patient, or while the part is still cut open.</summary>
    [DataField]
    public bool NeedsWounds;

    /// <summary>Null: does not matter. Otherwise whether the brain has to be lobotomized.</summary>
    [DataField]
    public bool? Lobotomized;

    /// <summary>Only offered on someone carrying an Enclave charge.</summary>
    [DataField]
    public bool NeedsEnclaveCharge;
}

/// <summary>
/// One step of an <see cref="F14SurgeryPrototype"/>.
/// </summary>
[Prototype]
public sealed partial class F14SurgeryStepPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>Shown over the surgeon when the step starts. Gets $user, $target and $part.</summary>
    [DataField(required: true)]
    public LocId Popup;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    /// <summary>What the surgeon has to hold. Null means bare hands will do.</summary>
    [DataField]
    public F14SurgeryToolKind? Tool;

    /// <summary>Seconds, before tool speed and Intelligence.</summary>
    [DataField]
    public float Duration = 2f;

    /// <summary>Marks this puts on the part. The step counts as done once all of them are there.</summary>
    [DataField]
    public F14SurgeryMarks Add;

    /// <summary>Marks this takes off the part. The step counts as done once none of them are left.</summary>
    [DataField]
    public F14SurgeryMarks Remove;

    [DataField]
    public F14SurgeryAction Action;

    /// <summary>Carries on by itself until there is nothing left to do.</summary>
    [DataField]
    public bool Repeat;

    /// <summary>The patient screams when it is done, unless they are asleep or under anesthesia.</summary>
    [DataField]
    public bool Scream;

    /// <summary>For <see cref="F14SurgeryAction.TendWounds"/>: the damage group it heals.</summary>
    [DataField]
    public ProtoId<Content.Shared.Damage.Prototypes.DamageGroupPrototype>? TendGroup;

    /// <summary>For <see cref="F14SurgeryAction.TendWounds"/>: flat healing per go (negative numbers).</summary>
    [DataField]
    public DamageSpecifier? TendDamage;

    /// <summary>For <see cref="F14SurgeryAction.TendWounds"/>: extra healing per type, as a share of the group's damage.</summary>
    [DataField]
    public float TendMultiplier = 0.175f;

    /// <summary>
    /// For <see cref="F14SurgeryAction.InsertOrgan"/>: damage types cleared in full when a fresh organ from another body goes in.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<Content.Shared.Damage.Prototypes.DamageTypePrototype>> FreshOrganHeals = new();

    /// <summary>For <see cref="F14SurgeryAction.InsertOrgan"/>: a fresh organ also resets the patient's rot.</summary>
    [DataField]
    public bool FreshOrganResetsRot;

    /// <summary>How much this soils tools and gloves (the clean system takes a tenth of it).</summary>
    [DataField]
    public float Dirtiness = 5f;
}

/// <summary>
/// Gives items we do not own (Wizden's) a use in surgery without touching their prototypes. Applies to the listed
/// entities and everything that inherits from them; the closest ancestor wins, and an item's own
/// <see cref="F14SurgeryToolComponent"/> beats all of it.
/// </summary>
[Prototype]
public sealed partial class F14SurgeryToolProfilePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public HashSet<EntProtoId> Entities = new();

    /// <summary>What it can do, and how fast (1 is a proper tool, lower is slower).</summary>
    [DataField(required: true)]
    public Dictionary<F14SurgeryToolKind, float> Kinds = new();

    [DataField]
    public Robust.Shared.Audio.SoundSpecifier? StartSound;

    [DataField]
    public Robust.Shared.Audio.SoundSpecifier? EndSound;
}
