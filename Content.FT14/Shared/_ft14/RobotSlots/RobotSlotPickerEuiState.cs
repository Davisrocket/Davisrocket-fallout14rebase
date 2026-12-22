// #Cythisiax Added - what the robot picker popup shows and what it sends back
using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.RobotSlots;

/// <summary>
/// The list of robot bodies the popup shows, opened before the player spawns in.
/// </summary>
[Serializable, NetSerializable]
public sealed class RobotSlotPickerEuiState : EuiStateBase
{
    public string Title;
    public List<RobotSlotPickerEntry> Entries;

    public RobotSlotPickerEuiState(string title, List<RobotSlotPickerEntry> entries)
    {
        Title = title;
        Entries = entries;
    }
}

/// <summary>
/// One button on the popup, with the mob used for its little preview picture
/// and a name picked from that robot's own name list.
/// </summary>
[Serializable, NetSerializable]
public sealed class RobotSlotPickerEntry
{
    public int Index;
    public string Label;
    public string? PreviewPrototype;
    public string SuggestedName;

    /// <summary>
    /// False when this body gets a call sign as its name, so there is no name to type.
    /// </summary>
    public bool CanName;

    public RobotSlotPickerEntry(int index, string label, string? previewPrototype, string suggestedName, bool canName)
    {
        Index = index;
        Label = label;
        PreviewPrototype = previewPrototype;
        SuggestedName = suggestedName;
        CanName = canName;
    }
}

/// <summary>
/// Sent when the player hits join with a robot picked and a name typed in.
/// </summary>
[Serializable, NetSerializable]
public sealed class RobotSlotPickMessage : EuiMessageBase
{
    public int Index;
    public string Name;

    public RobotSlotPickMessage(int index, string name)
    {
        Index = index;
        Name = name;
    }
}

/// <summary>
/// Sent when the player wants a different random name for one robot.
/// </summary>
[Serializable, NetSerializable]
public sealed class RobotSlotRerollNameMessage : EuiMessageBase
{
    public int Index;

    public RobotSlotRerollNameMessage(int index)
    {
        Index = index;
    }
}
