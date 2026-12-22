using Content.Shared._ft14.Special;
using Content.Shared.Alert;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Blessings;

/// <summary>
/// A New Canaanite Covenant Blessing. Cast like a warcry: the priest prays aloud, then either
/// everyone alive within range (area action) or the chosen person (target action) is blessed.
/// Balance lives here so tuning is a YAML edit.
/// </summary>
[Prototype]
public sealed partial class BlessingPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>Spoken in character by the priest when the prayer starts.</summary>
    [DataField(required: true)]
    public LocId Chant;

    /// <summary>Action granted to the priest when the book is read.</summary>
    [DataField(required: true)]
    public EntProtoId Action;

    /// <summary>Uninterrupted prayer time before the blessing lands.</summary>
    [DataField]
    public TimeSpan CastTime = TimeSpan.FromSeconds(5);

    /// <summary>Base duration, scaled by the priest's Charisma like a warcry.</summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(10);

    /// <summary>Area blessings only: base radius in tiles around the priest, scaled by Charisma like a warcry.</summary>
    [DataField]
    public float Range = 4f;

    /// <summary>Area blessings only: colour of the radius circle shown for 2 s when the prayer lands.</summary>
    [DataField]
    public Color OverlayColor = Color.Gold;

    [DataField]
    public SpecialStat? SpecialStat;

    [DataField]
    public int SpecialModifier;

    /// <summary>Damage healed every second while the blessing lasts.</summary>
    [DataField]
    public Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2> HealPerSecond = new();

    /// <summary>Fraction added to the crit threshold, e.g. 0.15 = 15% more damage before crit.</summary>
    [DataField]
    public float CritThresholdBonus;

    [DataField(required: true)]
    public ProtoId<AlertPrototype> Alert;
}
