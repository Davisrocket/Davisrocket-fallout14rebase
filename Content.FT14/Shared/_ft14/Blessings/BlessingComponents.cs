using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Blessings;

/// <summary>
/// Marks someone allowed to read blessing books (New Canaanite Priest, Town Chaplain, Priestess of Mars).
/// Tracks the blessings they learned this round.
/// </summary>
[RegisterComponent]
public sealed partial class BlessingCasterComponent : Component
{
    [DataField]
    public int MaxBlessings = 2;

    [DataField]
    public List<ProtoId<BlessingPrototype>> Known = new();
}

/// <summary>A book that teaches one blessing when read in hand.</summary>
[RegisterComponent]
public sealed partial class BlessingBookComponent : Component
{
    [DataField(required: true)]
    public ProtoId<BlessingPrototype> Blessing;
}

/// <summary>A blessing currently on this mob. One at a time.</summary>
[RegisterComponent]
public sealed partial class ActiveBlessingComponent : Component
{
    [ViewVariables]
    public ProtoId<BlessingPrototype> Blessing;

    [ViewVariables]
    public TimeSpan EndTime;

    [ViewVariables]
    public TimeSpan NextHeal;

    /// <summary>Crit threshold damage added by the blessing, removed on expiry.</summary>
    [ViewVariables]
    public FixedPoint2 AppliedThresholdBonus;
}
