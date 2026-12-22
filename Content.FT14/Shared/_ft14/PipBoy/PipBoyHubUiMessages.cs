// #Misfits Add - PipBoy Hub UI message events (client → server).
// #Cythisiax Edited - promoted from F14Pending.
using Content.Shared.CartridgeLoader;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.PipBoy;

/// <summary>
/// Message sent from the PipBoy Hub UI to the server.
/// </summary>
[Serializable, NetSerializable]
public sealed class PipBoyHubUiMessageEvent : CartridgeMessageEvent
{
    public readonly PipBoyHubMessageType Type;

    /// <summary>Target PipBoy/NanoChat number (for contacts/directory actions).</summary>
    public readonly uint? TargetNumber;

    /// <summary>Group ID (for group actions).</summary>
    public readonly uint? GroupId;

    /// <summary>Text content (group name, message text, password, etc.).</summary>
    public readonly string? Content;

    /// <summary>Job title typed in the messenger's new and edit chat windows.</summary>
    public readonly string? Job;

    public PipBoyHubUiMessageEvent(PipBoyHubMessageType type,
        uint? targetNumber = null,
        uint? groupId = null,
        string? content = null,
        string? job = null)
    {
        Type = type;
        TargetNumber = targetNumber;
        GroupId = groupId;
        Content = content;
        Job = job;
    }
}

/// <summary>
/// The private half of the Pip-Boy screen. It is sent only to players who have the Pip-Boy open, never put in the
/// PDA's UI state, because that state reaches every client nearby.
/// </summary>
[Serializable, NetSerializable]
public sealed class PipBoyPrivateDataEvent : EntityEventArgs
{
    public NetEntity Loader;
    public uint OwnNumber;
    public List<PipBoyDirectMessage> Messages = new();
    public Dictionary<uint, PipBoyChat> Chats = new();
    public uint? CurrentChat;
    public bool Muted;
    /// <summary>The last thing the messenger tried did not reach anyone.</summary>
    public bool SendFailed;
    /// <summary>Set when the open chat's number now belongs to someone else.</summary>
    public string? NewHolderName;
}

/// <summary>The number shown on the Pip-Boy's home screen, sent only to players who have the Pip-Boy open.</summary>
[Serializable, NetSerializable]
public sealed class PipBoyNumberEvent : EntityEventArgs
{
    public NetEntity Loader;
    public NetEntity Card;
    public uint Number;
}

[Serializable, NetSerializable]
public enum PipBoyHubMessageType : byte
{
    // ── Contacts ──
    /// <summary>Send a contact request to TargetNumber.</summary>
    ContactAdd,
    /// <summary>Accept an incoming contact request from TargetNumber.</summary>
    ContactAccept,
    /// <summary>Reject / remove a contact by TargetNumber.</summary>
    ContactReject,
    /// <summary>Toggle whether we share our location with TargetNumber.</summary>
    ContactToggleLocation,
    /// <summary>Quick-message a contact. Content = message text, TargetNumber = recipient.</summary>
    ContactSendMessage,
    /// <summary>Set personal notes on a contact. TargetNumber + Content = notes text.</summary>
    ContactSetNote,

    // ── Groups ──
    /// <summary>Create a new group. Content = group name.</summary>
    GroupCreate,
    /// <summary>Join a group by GroupId. Content = password (for encrypted groups).</summary>
    GroupJoin,
    /// <summary>Leave a group by GroupId.</summary>
    GroupLeave,
    /// <summary>Toggle our map tracking for GroupId.</summary>
    GroupToggleMapTracking,
    /// <summary>Send a group message. GroupId + Content.</summary>
    GroupSendMessage,
    /// <summary>Select a group to view its messages/tracking. GroupId.</summary>
    GroupSelect,
    /// <summary>Add a waypoint at sender's position. GroupId + Content = label.</summary>
    GroupAddWaypoint,
    /// <summary>Remove a waypoint by index. GroupId + Content = index string.</summary>
    GroupRemoveWaypoint,
    /// <summary>Set or clear group password. GroupId + Content = password (empty to remove).</summary>
    GroupSetPassword,

    // ── Directory ──
    /// <summary>Toggle our own visibility in the directory.</summary>
    DirectoryToggleVisibility,
    /// <summary>Send message to a directory entry. TargetNumber + Content.</summary>
    DirectorySendMessage,

    // ── Password / Lock ──
    /// <summary>Set or change password. Content = new password (empty to remove).</summary>
    PasswordSet,
    /// <summary>Attempt to unlock. Content = password attempt.</summary>
    PasswordUnlock,
    /// <summary>Lock the PipBoy Hub manually.</summary>
    Lock,

    // ── SOS Beacon ──
    /// <summary>Broadcast SOS emergency beacon to all accepted contacts.</summary>
    SosBeacon,

    // ── Status ──
    /// <summary>Set presence status. Content = "statusEnum|optional status message".</summary>
    SetStatus,

    // ── Dead Drops ──
    /// <summary>Create a dead drop at current position. Content = message, TargetNumber = optional recipient.</summary>
    DeadDropCreate,
    /// <summary>Collect (read and remove) a nearby dead drop. Content = drop ID string.</summary>
    DeadDropCollect,

    // ── Messenger ──
    /// <summary>Start a chat with TargetNumber. Content = name, Job = job title.</summary>
    ChatNew,
    /// <summary>Open the chat with TargetNumber (null closes it).</summary>
    ChatSelect,
    /// <summary>Rename the chat with TargetNumber. Content = name, Job = job title.</summary>
    ChatEdit,
    /// <summary>Delete the chat with TargetNumber from this Pip-Boy.</summary>
    ChatDelete,
    /// <summary>Mute or unmute message pop-ups.</summary>
    ChatMute,
    /// <summary>Send Content to the chat with TargetNumber.</summary>
    ChatSend,
}
