// #Misfits Add - PipBoy Network component.
// Adds contacts, groups, directory visibility, password lock, status, and SOS alerts to ID card entities.
// #Cythisiax Edited - NanoChatCard is not ported: the server attaches this to every ID card on startup (PipBoyNetworkSystem) and keeps the Pip-Boy number and message log here.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.PipBoy;

/// <summary>
/// Adds PipBoy networking features to an ID card entity (the card inserted in a Pip-Boy).
/// Placed directly on map entities in prototypes/maps. Examine text is handled by <see cref="SharedPipBoyNetworkSystem"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class PipBoyNetworkComponent : Component
{
    // #Cythisiax Added - there is no NanoChat card, so the Pip-Boy number lives here. The server hands it out on MapInit.
    /// <summary>The Pip-Boy number other users type in to add this one as a contact. Null until the server assigns it.</summary>
    [DataField]
    public uint? Number;

    // #Cythisiax Added - replaces the NanoChat message log. Newest last, capped at PipBoyDirectMessage.MaxStored.
    /// <summary>Direct messages sent and received through contacts and the directory.</summary>
    [DataField]
    public List<PipBoyDirectMessage> Messages = new();

    /// <summary>Messenger conversations: names, job titles and unread marks, keyed by the other number.</summary>
    [DataField]
    public Dictionary<uint, PipBoyChat> Chats = new();

    /// <summary>Whether direct message pop-ups are muted.</summary>
    [DataField]
    public bool MessagesMuted;

    /// <summary>Whether this PipBoy appears in the directory/masterlist to other PipBoys.</summary>
    [DataField, AutoNetworkedField]
    public bool IsVisible = true;

    /// <summary>
    /// Password string for locking (stored server-side, never sent to client).
    /// Null means no password is set.
    /// </summary>
    [DataField]
    public string? Password;

    /// <summary>Whether the PipBoy Hub is currently locked (requires password to access).</summary>
    [DataField, AutoNetworkedField]
    public bool IsLocked;

    /// <summary>Contacts keyed by their NanoChat/PipBoy number.</summary>
    [DataField]
    public Dictionary<uint, PipBoyContact> Contacts = new();

    /// <summary>Group memberships keyed by group ID.</summary>
    [DataField]
    public Dictionary<uint, PipBoyGroupMembership> Groups = new();

    /// <summary>Presence status shown to other PipBoy users.</summary>
    [DataField]
    public PipBoyPresenceStatus PresenceStatus = PipBoyPresenceStatus.Available;

    /// <summary>Custom status message shown alongside presence status.</summary>
    [DataField]
    public string? StatusMessage;

    /// <summary>Received SOS alerts from contacts. Cleared when viewed.</summary>
    [DataField]
    public List<PipBoySosAlert> SosAlerts = new();
}
