// #Cythisiax Added - Power armour frame: lamp on a helmet part, toggled by the pilot.
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Put this and a PointLight (disabled by default) on a helmet part. While the helmet is fitted and intact and the
/// frame has a pilot, the pilot gets a toggle action for the lamp. Wizden's HandheldLight is not used because it needs
/// its own battery; this lamp draws from the frame's fusion core instead (see PowerArmorEnergySystem).
/// </summary>
[RegisterComponent]
public sealed partial class PowerArmorHelmetLightComponent : Component
{
    /// <summary>Toggle action granted to the pilot. It lives in the helmet's action container.</summary>
    [DataField]
    public EntProtoId Action = "ActionToggleLight";

    /// <summary>The spawned action entity. Server side only.</summary>
    [DataField]
    public EntityUid? ActionEntity;
}
