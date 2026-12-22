// #Cythisiax Added - ported from fork Vertibird/Aircraft (Misfits) onto Wizden + CMU z-levels; see Content.FT14/Resources/Locale and F14Pending notes.
// #Misfits Add - Vertibird airframe repair. Separate from RepairableComponent so trained
// crew can work faster, which plain RepairableSystem gives no hook for.
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Tools;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Vertibird;

[RegisterComponent]
public sealed partial class VertibirdRepairComponent : Component
{
    /// <summary>
    /// Damage healed per completed repair. Negative values heal.
    /// </summary>
    [DataField]
    public DamageSpecifier? Damage;

    [DataField]
    public int FuelCost = 10;

    [DataField]
    public ProtoId<ToolQualityPrototype> QualityNeeded = "Welding";

    /// <summary>
    /// Base do-after seconds for someone with no vertibird training.
    /// </summary>
    [DataField]
    public float DoAfterDelay = 8f;
}

[Serializable, NetSerializable]
public sealed partial class VertibirdRepairFinishedEvent : SimpleDoAfterEvent;
