// #Cythisiax Added - Power armour frame: climate control on a torso part.
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Put this on a torso part. While the torso is fitted and intact and the frame has a pilot, the pilot gets a toggle
/// action that seals the frame's air supply. Costs ClimateDrawRate from the core while on.
/// </summary>
[RegisterComponent]
public sealed partial class PowerArmorClimateControlComponent : Component
{
    /// <summary>Toggle action granted to the pilot. It lives in the torso's action container.</summary>
    [DataField]
    public EntProtoId Action = "ActionPowerArmorToggleClimate";

    /// <summary>The spawned action entity. Server side only.</summary>
    [DataField]
    public EntityUid? ActionEntity;
}

/// <summary>
/// Raised on the frame, server side, when climate control switches on or off. A server system seals or unseals the air.
/// </summary>
[ByRefEvent]
public readonly record struct PowerArmorClimateChangedEvent(EntityUid Frame, bool On);
