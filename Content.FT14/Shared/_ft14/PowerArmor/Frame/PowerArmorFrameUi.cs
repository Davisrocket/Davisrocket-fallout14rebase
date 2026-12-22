// #Cythisiax Added - Messages for the power armour frame parts window.
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.PowerArmor.Frame;

[Serializable, NetSerializable]
public enum PowerArmorFrameUiKey : byte
{
    Key,
}

/// <summary>One slot on the parts window. <see cref="Part"/> is null when the slot is empty.</summary>
[Serializable, NetSerializable]
public readonly record struct PowerArmorSlotState(
    PowerArmorPartSlot Slot,
    NetEntity? Part,
    string Name,
    int Integrity,
    int MaxIntegrity,
    bool Broken);

[Serializable, NetSerializable]
public sealed class PowerArmorFrameUiState(
    List<PowerArmorSlotState> slots,
    bool docked,
    bool piloted,
    NetEntity? core,
    float coreCharge,
    bool coreless) : BoundUserInterfaceState
{
    public readonly List<PowerArmorSlotState> Slots = slots;
    public readonly bool Docked = docked;
    public readonly bool Piloted = piloted;
    public readonly NetEntity? Core = core;

    /// <summary>Core charge, 0 to 1.</summary>
    public readonly float CoreCharge = coreCharge;

    /// <summary>The frame needs no core, so the core box only shows when one was left in it.</summary>
    public readonly bool Coreless = coreless;
}

/// <summary>Clicked a part slot: removes the fitted part, or fits a matching part from the user's hands.</summary>
[Serializable, NetSerializable]
public sealed class PowerArmorSlotMessage(PowerArmorPartSlot slot) : BoundUserInterfaceMessage
{
    public readonly PowerArmorPartSlot Slot = slot;
}

/// <summary>Clicked the core: takes it out, or puts in the one in the user's hand.</summary>
[Serializable, NetSerializable]
public sealed class PowerArmorCoreMessage : BoundUserInterfaceMessage;

/// <summary>Docks the frame at the nearest station, or undocks it.</summary>
[Serializable, NetSerializable]
public sealed class PowerArmorDockMessage : BoundUserInterfaceMessage;
