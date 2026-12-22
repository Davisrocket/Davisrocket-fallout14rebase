// #Cythisiax Added - Messages for the train panel in the admin Staff tab.
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Train;

/// <summary>
/// The places the train can be sent to.
/// </summary>
[Serializable, NetSerializable]
public enum TrainPlace : byte
{
    WarZone,
    Wendover,
    GlowingSea,
    RandomTown, // #Cythisiax Added - a fresh town on the branch line off Wendover, never the same twice a round
    Mohave, // #Cythisiax Added - Mohave Valley, the stop past the Glowing Sea
}

/// <summary>
/// The panel asking the server where the train is right now.
/// </summary>
[Serializable, NetSerializable]
public sealed class TrainPanelRequestEvent(NetEntity? console = null) : EntityEventArgs // #Cythisiax Edited - set when asked from a conductor console
{
    public readonly NetEntity? Console = console;
}

/// <summary>
/// An admin pressed one of the place buttons on the panel.
/// </summary>
[Serializable, NetSerializable]
public sealed class TrainPanelSendEvent(TrainPlace place, NetEntity? console = null) : EntityEventArgs // #Cythisiax Edited
{
    public readonly TrainPlace Place = place;

    /// <summary>
    /// The conductor console it was pressed on, or null from the admin Staff tab.
    /// </summary>
    public readonly NetEntity? Console = console;
}

// #Cythisiax Added - the conductor console on the train opens the same panel
[Serializable, NetSerializable]
public enum TrainConsoleUiKey : byte
{
    Key,
}

/// <summary>
/// An admin pressed the button to load the train in.
/// </summary>
[Serializable, NetSerializable]
public sealed class TrainPanelLoadEvent : EntityEventArgs;

/// <summary>
/// The server telling the panel where the train is and where it's going.
/// </summary>
[Serializable, NetSerializable]
public sealed class TrainPanelStateEvent(bool hasTrain, TrainPlace? parkedAt, TrainPlace? headingTo, string status, string? note,
    int townsLeft = 0) // #Cythisiax Edited - how many random towns are left this round
    : EntityEventArgs
{
    /// <summary>
    /// How many random towns haven't been used yet this round.
    /// </summary>
    public readonly int TownsLeft = townsLeft;

    public readonly bool HasTrain = hasTrain;

    /// <summary>
    /// Where it's sitting, or null while it's on the move.
    /// </summary>
    public readonly TrainPlace? ParkedAt = parkedAt;

    /// <summary>
    /// Where it's going, or null while it's parked.
    /// </summary>
    public readonly TrainPlace? HeadingTo = headingTo;

    /// <summary>
    /// A plain line saying what it's up to.
    /// </summary>
    public readonly string Status = status;

    /// <summary>
    /// How the last button press went, or null when this is just a refresh.
    /// </summary>
    public readonly string? Note = note;
}
