// #Cythisiax Added - Events shared by the power armour frame systems.
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Raised on the frame, on both sides, after its startup, a part fitted, a part removed, a part broken or a part repaired.
/// Only the frame system raises it. Listen here instead of to container messages on the frame.
/// </summary>
[ByRefEvent]
public readonly record struct PowerArmorPartsChangedEvent(EntityUid Frame);

/// <summary>
/// Raised on the frame when its pilot changes. Only the frame system raises it, from its VehicleOperatorSetEvent handler.
/// </summary>
[ByRefEvent]
public readonly record struct PowerArmorPilotChangedEvent(EntityUid Frame, EntityUid? NewPilot, EntityUid? OldPilot);

/// <summary>DoAfter for fitting the used part into its slot on a docked frame.</summary>
[Serializable, NetSerializable]
public sealed partial class PowerArmorFitPartDoAfterEvent : SimpleDoAfterEvent;

/// <summary>DoAfter for removing the part in <see cref="Slot"/> from a docked frame.</summary>
[Serializable, NetSerializable]
public sealed partial class PowerArmorRemovePartDoAfterEvent : DoAfterEvent
{
    [DataField]
    public PowerArmorPartSlot Slot;

    private PowerArmorRemovePartDoAfterEvent()
    {
    }

    public PowerArmorRemovePartDoAfterEvent(PowerArmorPartSlot slot)
    {
        Slot = slot;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}

/// <summary>DoAfter for welding the most damaged part fitted to the frame.</summary>
[Serializable, NetSerializable]
public sealed partial class PowerArmorWeldDoAfterEvent : SimpleDoAfterEvent;

/// <summary>DoAfter for docking the target frame at the used station (or undocking, when <see cref="Undock"/> is set).</summary>
[Serializable, NetSerializable]
public sealed partial class PowerArmorDockDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetEntity Station;

    [DataField]
    public bool Undock;

    private PowerArmorDockDoAfterEvent()
    {
    }

    public PowerArmorDockDoAfterEvent(NetEntity station, bool undock)
    {
        Station = station;
        Undock = undock;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}

/// <summary>Sprite layer map keys for the frame composite.</summary>
[Serializable, NetSerializable]
public enum PowerArmorFrameVisualLayers : byte
{
    Frame,
    LegLeft,
    LegRight,
    Torso,
    ArmLeft,
    ArmRight,
    Helmet,
    // Bare frame regions. Frame (the Mech base layer) is the frame's torso; these are the limbs.
    // Each region hides while its part is fitted, so nothing of the bare frame shows on a full set.
    FrameArmLeft,
    FrameArmRight,
    FrameLegLeft,
    FrameLegRight,
}

/// <summary>
/// Static hooks so the client visual system hears about frame changes without a second subscription
/// to the frame events (the shared systems already own those pairs). Set by the client system, cleared on shutdown.
/// </summary>
public static class PowerArmorFrameClientHooks
{
    /// <summary>Called on the client by the frame system right after it raises <see cref="PowerArmorPartsChangedEvent"/>.</summary>
    public static Action<EntityUid>? PartsChanged;

    /// <summary>Called on the client by the frame system right after it raises <see cref="PowerArmorPilotChangedEvent"/>.</summary>
    public static Action<EntityUid>? PilotChanged;
}
