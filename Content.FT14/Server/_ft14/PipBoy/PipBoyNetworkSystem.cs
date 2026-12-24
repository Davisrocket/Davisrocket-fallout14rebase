// #Misfits Add - PipBoy Network System (server).
// Manages group directory, contact logic, location tracking, password validation,
// SOS beacons, waypoints, dead drops, encrypted channels, and status.
// #Cythisiax Edited - ported onto Wizden. Replaces the stub that stood here.
//  - There is no NanoChat: the Pip-Boy number and the direct message log live on PipBoyNetworkComponent now
//    (FindCardByNumber, SetNumber, SendDirectMessage and friends take over what NanoChatCardComponent did).
//  - The old "PdaUid" that NanoChat tracked is worked out from the container the ID card sits in (TryGetPipBoy).
//  - ID cards get PipBoyNetworkComponent on startup here, as the old shared NanoChatCard hook did.
using Content.Server.Administration.Logs;
using Content.Server.Power.Components;
using Content.Shared._ft14.PipBoy;
using Content.Shared.Access.Components;
using Content.Shared.CartridgeLoader;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.PDA;
using Content.Shared.Radio.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._ft14.PipBoy;

/// <summary>
/// Server-side system that manages the global PipBoy network state:
/// group registry, contact acceptance handshake, directory queries, location gathering,
/// SOS beacons, waypoints, dead drops, encrypted channels, and presence status.
/// </summary>
public sealed partial class PipBoyNetworkSystem : SharedPipBoyNetworkSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;

    // Global group registry (ephemeral, lives for the round).
    private readonly Dictionary<uint, PipBoyGroupData> _groups = new();
    private uint _nextGroupId = 1;

    // Global dead drop registry, with the map each drop was left on.
    private readonly Dictionary<uint, (PipBoyDeadDrop Drop, MapId Map)> _deadDrops = new();
    private uint _nextDeadDropId = 1;

    // #Cythisiax Added - number -> ID card entity. Kept up to date by EnsureNumber/SetNumber and ComponentShutdown.
    private readonly Dictionary<uint, EntityUid> _numbers = new();

    private const uint MinNumber = 1000;
    private const uint MaxNumber = 9999;

    private const int MaxPasswordLength = 32;

    private readonly Dictionary<(EntityUid Card, PipBoyCooldown Kind), TimeSpan> _cooldowns = new();

    public override void Initialize()
    {
        base.Initialize();

        // #Cythisiax Edited - ID card prototypes declare PipBoyNetwork in YAML; adding it at startup broke Wizden's PrototypeSaveTest.
        SubscribeLocalEvent<PipBoyNetworkComponent, MapInitEvent>(OnNetworkMapInit);
        SubscribeLocalEvent<PipBoyNetworkComponent, ComponentShutdown>(OnNetworkShutdown);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundCleanup);
    }

    private void OnRoundCleanup(RoundRestartCleanupEvent args)
    {
        _groups.Clear();
        _deadDrops.Clear();
        _cooldowns.Clear();
        _nextGroupId = 1;
        _nextDeadDropId = 1;
    }

    /// <summary>True if the card may do this again now, and starts the wait for the next time.</summary>
    public bool TryCooldown(EntityUid card, PipBoyCooldown kind)
    {
        var now = _timing.CurTime;
        if (_cooldowns.TryGetValue((card, kind), out var ready) && now < ready)
            return false;

        var wait = kind switch
        {
            PipBoyCooldown.Sos => TimeSpan.FromSeconds(10),
            PipBoyCooldown.ContactRequest => TimeSpan.FromSeconds(2),
            _ => TimeSpan.FromSeconds(0.5),
        };
        _cooldowns[(card, kind)] = now + wait;
        return true;
    }

    /// <summary>Passwords are trimmed and cut the same way when they are set and when they are typed in.</summary>
    public static string? NormalizePassword(string? password)
    {
        password = password?.Trim();
        if (string.IsNullOrEmpty(password))
            return null;

        return password.Length > MaxPasswordLength ? password[..MaxPasswordLength] : password;
    }

    #region Numbers

    private void OnNetworkMapInit(Entity<PipBoyNetworkComponent> ent, ref MapInitEvent args)
    {
        EnsureNumber(ent.Owner, ent.Comp);
    }

    private void OnNetworkShutdown(Entity<PipBoyNetworkComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Number is { } number && _numbers.TryGetValue(number, out var holder) && holder == ent.Owner)
            _numbers.Remove(number);
    }

    /// <summary>
    /// Gives the card a Pip-Boy number if it has none yet (or if its number is already taken by another card).
    /// Returns the number, or 0 if the card has no PipBoyNetworkComponent.
    /// </summary>
    public uint EnsureNumber(EntityUid card, PipBoyNetworkComponent? net = null)
    {
        if (!Resolve(card, ref net, false))
            return 0;

        if (net.Number is { } existing && existing != 0)
        {
            if (!_numbers.TryGetValue(existing, out var holder))
            {
                _numbers[existing] = card;
                return existing;
            }

            if (holder == card)
                return existing;
            // Another card already uses this number (e.g. two cards copied from the same map). Fall through and pick a new one.
        }

        var number = PickFreeNumber();
        net.Number = number;
        _numbers[number] = card;
        return number;
    }

    private uint PickFreeNumber()
    {
        for (var i = 0; i < 100; i++)
        {
            var candidate = (uint) _random.Next((int) MinNumber, (int) MaxNumber + 1);
            if (!_numbers.ContainsKey(candidate))
                return candidate;
        }

        // The 4 digit range is crowded, count upwards from the end of it.
        var next = MaxNumber + 1;
        while (_numbers.ContainsKey(next))
            next++;
        return next;
    }

    /// <summary>
    /// Forces a specific number onto a card (virtual cards made by the bunker computers use this).
    /// Returns false if another card already holds that number.
    /// </summary>
    public bool SetNumber(EntityUid card, uint number)
    {
        var net = EnsureComp<PipBoyNetworkComponent>(card);

        if (_numbers.TryGetValue(number, out var holder) && holder != card)
            return false;

        if (net.Number is { } old && _numbers.TryGetValue(old, out var oldHolder) && oldHolder == card)
            _numbers.Remove(old);

        net.Number = number;
        _numbers[number] = card;
        return true;
    }

    /// <summary>The Pip-Boy number of an ID card, or null if it has none.</summary>
    public uint? GetNumber(EntityUid card)
    {
        if (!TryComp<PipBoyNetworkComponent>(card, out var net))
            return null;

        var number = EnsureNumber(card, net);
        return number == 0 ? null : number;
    }

    #endregion

    /// <summary>Remove a round-scoped channel owned by a subsystem.</summary>
    public void RemoveGroup(uint groupId) => _groups.Remove(groupId);

    #region Groups

    /// <summary>Create a new group. Returns the group ID.</summary>
    public uint CreateGroup(string name, uint creatorNumber)
    {
        var id = _nextGroupId++;
        return CreateGroupWithId(id, name, creatorNumber);
    }

    /// <summary>
    /// #Misfits Add - Create a group with a user-chosen ID.
    /// Returns 0 if the ID is already in use; otherwise returns the group ID.
    /// </summary>
    public uint CreateGroupWithId(uint id, string name, uint creatorNumber)
    {
        if (_groups.ContainsKey(id))
            return 0; // ID already taken

        // Keep _nextGroupId ahead of any manually assigned IDs
        if (id >= _nextGroupId)
            _nextGroupId = id + 1;

        var group = new PipBoyGroupData
        {
            GroupId = id,
            GroupName = name,
            CreatorNumber = creatorNumber,
        };
        group.Members.Add(creatorNumber);
        _groups[id] = group;
        return id;
    }

    /// <summary>Try to add a member to a group. Returns false if wrong password or group not found.</summary>
    public bool JoinGroup(uint groupId, uint memberNumber, string? password = null)
    {
        if (!_groups.TryGetValue(groupId, out var group))
            return false;

        // Encrypted channel: check password
        if (group.Password != null && group.Password != password)
            return false;

        return group.Members.Add(memberNumber);
    }

    /// <summary>Remove a member from a group.</summary>
    public void LeaveGroup(uint groupId, uint memberNumber)
    {
        if (!_groups.TryGetValue(groupId, out var group))
            return;

        group.Members.Remove(memberNumber);

        // Clean up empty groups
        if (group.Members.Count == 0)
            _groups.Remove(groupId);
    }

    /// <summary>Add a message to a group chat.</summary>
    public void AddGroupMessage(uint groupId, PipBoyGroupMessage message, EntityUid actor)
    {
        if (!_groups.TryGetValue(groupId, out var group))
            return;

        group.Messages.Add(message);
        _adminLogger.Add(LogType.Chat, LogImpact.Low,
            $"{ToPrettyString(actor):user} sent a Pip-Boy message to group {groupId} from #{message.SenderId}: {message.Content}");

        // Cap history at 200 messages
        if (group.Messages.Count > 200)
            group.Messages.RemoveRange(0, group.Messages.Count - 200);
    }

    /// <summary>Get group data by ID.</summary>
    public PipBoyGroupData? GetGroup(uint groupId)
    {
        return _groups.GetValueOrDefault(groupId);
    }

    public bool IsGroupMember(uint groupId, uint number)
    {
        return _groups.TryGetValue(groupId, out var group) && group.Members.Contains(number);
    }

    /// <summary>Get all groups a member belongs to.</summary>
    public List<PipBoyGroupInfo> GetGroupsForMember(uint memberNumber, Dictionary<uint, PipBoyGroupMembership> memberships)
    {
        var result = new List<PipBoyGroupInfo>();
        foreach (var (gId, membership) in memberships)
        {
            if (_groups.TryGetValue(gId, out var group) && group.Members.Contains(memberNumber))
            {
                result.Add(new PipBoyGroupInfo(gId, group.GroupName, group.Members.Count,
                    membership.MapTrackingEnabled, group.Password != null));
            }
        }
        return result;
    }

    #endregion

    #region Contacts

    /// <summary>
    /// Send a contact request from <paramref name="senderNumber"/> to <paramref name="targetNumber"/>.
    /// Creates PendingOutgoing on sender and PendingIncoming on target.
    /// </summary>
    public bool SendContactRequest(uint senderNumber, uint targetNumber)
    {
        if (senderNumber == targetNumber)
            return false;

        var senderCard = FindCardByNumber(senderNumber);
        var targetCard = FindCardByNumber(targetNumber);
        if (senderCard == null || targetCard == null)
            return false;

        if (!TryComp<PipBoyNetworkComponent>(senderCard.Value, out var senderNet) ||
            !TryComp<PipBoyNetworkComponent>(targetCard.Value, out var targetNet))
            return false;

        // Already contacts or pending?
        if (senderNet.Contacts.ContainsKey(targetNumber))
            return false;

        var senderInfo = GetCardDisplayInfo(senderCard.Value);
        var targetInfo = GetCardDisplayInfo(targetCard.Value);

        senderNet.Contacts[targetNumber] = new PipBoyContact(
            targetNumber, targetInfo.Name, targetInfo.JobTitle, PipBoyContactStatus.PendingOutgoing);
        targetNet.Contacts[senderNumber] = new PipBoyContact(
            senderNumber, senderInfo.Name, senderInfo.JobTitle, PipBoyContactStatus.PendingIncoming);

        Dirty(senderCard.Value, senderNet);
        Dirty(targetCard.Value, targetNet);
        return true;
    }

    /// <summary>
    /// Accept an incoming contact request. Transitions both sides to Accepted.
    /// </summary>
    public bool AcceptContactRequest(uint acceptorNumber, uint requesterNumber)
    {
        var acceptorCard = FindCardByNumber(acceptorNumber);
        var requesterCard = FindCardByNumber(requesterNumber);
        if (acceptorCard == null || requesterCard == null)
            return false;

        if (!TryComp<PipBoyNetworkComponent>(acceptorCard.Value, out var acceptorNet) ||
            !TryComp<PipBoyNetworkComponent>(requesterCard.Value, out var requesterNet))
            return false;

        if (!acceptorNet.Contacts.TryGetValue(requesterNumber, out var inContact) ||
            inContact.Status != PipBoyContactStatus.PendingIncoming)
            return false;

        if (!requesterNet.Contacts.TryGetValue(acceptorNumber, out var outContact) ||
            outContact.Status != PipBoyContactStatus.PendingOutgoing)
            return false;

        acceptorNet.Contacts[requesterNumber] = inContact with { Status = PipBoyContactStatus.Accepted };
        requesterNet.Contacts[acceptorNumber] = outContact with { Status = PipBoyContactStatus.Accepted };

        Dirty(acceptorCard.Value, acceptorNet);
        Dirty(requesterCard.Value, requesterNet);
        return true;
    }

    /// <summary>
    /// Reject or remove a contact from both sides.
    /// </summary>
    public void RemoveContact(uint ownerNumber, uint targetNumber)
    {
        var ownerCard = FindCardByNumber(ownerNumber);
        if (ownerCard != null && TryComp<PipBoyNetworkComponent>(ownerCard.Value, out var ownerNet))
        {
            ownerNet.Contacts.Remove(targetNumber);
            Dirty(ownerCard.Value, ownerNet);
        }

        var targetCard = FindCardByNumber(targetNumber);
        if (targetCard != null && TryComp<PipBoyNetworkComponent>(targetCard.Value, out var targetNet))
        {
            targetNet.Contacts.Remove(ownerNumber);
            Dirty(targetCard.Value, targetNet);
        }
    }

    /// <summary>
    /// Toggle whether we share our location with a specific contact.
    /// Also mirrors the flag on the contact's side.
    /// </summary>
    public void ToggleLocationSharing(uint ownerNumber, uint targetNumber)
    {
        var ownerCard = FindCardByNumber(ownerNumber);
        if (ownerCard == null || !TryComp<PipBoyNetworkComponent>(ownerCard.Value, out var ownerNet))
            return;

        if (!ownerNet.Contacts.TryGetValue(targetNumber, out var contact) ||
            contact.Status != PipBoyContactStatus.Accepted)
            return;

        var newSharing = !contact.SharingLocation;
        ownerNet.Contacts[targetNumber] = contact with { SharingLocation = newSharing };
        Dirty(ownerCard.Value, ownerNet);

        // Mirror on the other side
        var targetCard = FindCardByNumber(targetNumber);
        if (targetCard != null && TryComp<PipBoyNetworkComponent>(targetCard.Value, out var targetNet))
        {
            if (targetNet.Contacts.TryGetValue(ownerNumber, out var mirror))
            {
                targetNet.Contacts[ownerNumber] = mirror with { TheyShareLocation = newSharing };
                Dirty(targetCard.Value, targetNet);
            }
        }
    }

    #endregion

    #region Direct Messages

    // #Cythisiax Added - replaces the NanoChat messaging the contacts and directory screens used.

    /// <summary>
    /// Sends a direct message between two Pip-Boy numbers. Both sides keep a copy in their message log.
    /// Returns false if either number does not belong to a card.
    /// </summary>
    public bool SendDirectMessage(uint senderNumber, uint targetNumber, string content, EntityUid? actor = null)
    {
        if (senderNumber == targetNumber || string.IsNullOrWhiteSpace(content))
            return false;

        var senderCard = FindCardByNumber(senderNumber);
        var targetCard = FindCardByNumber(targetNumber);
        if (senderCard == null || targetCard == null)
            return false;

        if (!TryComp<PipBoyNetworkComponent>(senderCard.Value, out var senderNet) ||
            !TryComp<PipBoyNetworkComponent>(targetCard.Value, out var targetNet))
            return false;

        if (content.Length > PipBoyDirectMessage.MaxContentLength)
            content = content[..PipBoyDirectMessage.MaxContentLength];

        var now = _timing.CurTime;
        var senderInfo = GetCardDisplayInfo(senderCard.Value);
        var targetInfo = GetCardDisplayInfo(targetCard.Value);

        AddStoredMessage(senderNet, new PipBoyDirectMessage(now, content, targetNumber, targetInfo.Name, true));
        AddStoredMessage(targetNet, new PipBoyDirectMessage(now, content, senderNumber, senderInfo.Name, false));

        NoteChat(senderNet, targetNumber, targetInfo, false);
        NoteChat(targetNet, senderNumber, senderInfo, true);

        _adminLogger.Add(LogType.Chat, LogImpact.Low,
            $"{ToPrettyString(actor ?? senderCard.Value):user} sent a Pip-Boy message from #{senderNumber} to {ToPrettyString(targetCard.Value):target} #{targetNumber}: {content}");

        var ev = new PipBoyDirectMessageSentEvent(targetCard.Value, senderNumber, targetNumber, senderInfo.Name, content);
        RaiseLocalEvent(ref ev);
        return true;
    }

    /// <summary>Remembers a conversation, keeping the name the owner may have given it.</summary>
    private void NoteChat(PipBoyNetworkComponent net, uint peer, (string Name, string? JobTitle) info, bool unread)
    {
        if (!net.Chats.TryGetValue(peer, out var chat))
            chat = new PipBoyChat(info.Name, info.JobTitle);

        chat.Unread |= unread;
        net.Chats[peer] = chat;
        TrimChats(net, peer);
    }

    /// <summary>Forgets the longest quiet conversations once there are too many.</summary>
    public void TrimChats(PipBoyNetworkComponent net, uint keep)
    {
        while (net.Chats.Count > PipBoyChat.MaxChats)
        {
            uint? oldest = null;
            var oldestTime = TimeSpan.MaxValue;
            foreach (var peer in net.Chats.Keys)
            {
                if (peer == keep)
                    continue;

                var last = TimeSpan.Zero;
                foreach (var message in net.Messages)
                {
                    if (message.PeerNumber == peer)
                        last = message.Timestamp;
                }

                if (oldest != null && last >= oldestTime)
                    continue;

                oldest = peer;
                oldestTime = last;
            }

            if (oldest == null)
                return;

            net.Chats.Remove(oldest.Value);
        }
    }

    public bool HasChat(PipBoyNetworkComponent net, uint peer)
    {
        if (net.Chats.ContainsKey(peer))
            return true;

        foreach (var message in net.Messages)
        {
            if (message.PeerNumber == peer)
                return true;
        }

        return false;
    }

    public void MarkChatRead(PipBoyNetworkComponent net, uint peer)
    {
        if (!net.Chats.TryGetValue(peer, out var chat) || !chat.Unread)
            return;

        chat.Unread = false;
        net.Chats[peer] = chat;
    }

    /// <summary>Removes this Pip-Boy's copy of a conversation. The other side keeps theirs.</summary>
    public void DeleteChat(PipBoyNetworkComponent net, uint peer)
    {
        net.Chats.Remove(peer);
        net.Messages.RemoveAll(message => message.PeerNumber == peer);
    }

    /// <summary>Every conversation on this Pip-Boy, including ones known only from the message log.</summary>
    public Dictionary<uint, PipBoyChat> GetChats(PipBoyNetworkComponent net)
    {
        var chats = new Dictionary<uint, PipBoyChat>(net.Chats);
        foreach (var message in net.Messages)
        {
            if (!chats.ContainsKey(message.PeerNumber))
                chats[message.PeerNumber] = new PipBoyChat(message.PeerName);
        }

        return chats;
    }

    /// <summary>
    /// The name now on a number, if it is not the one the newest message in that chat was exchanged with.
    /// Numbers are handed out again, and message logs are kept with the card.
    /// </summary>
    public string? GetNewHolderName(PipBoyNetworkComponent net, uint peer)
    {
        if (FindCardByNumber(peer) is not { } card)
            return null;

        for (var i = net.Messages.Count - 1; i >= 0; i--)
        {
            if (net.Messages[i].PeerNumber != peer)
                continue;

            var name = GetCardDisplayInfo(card).Name;
            return name == net.Messages[i].PeerName ? null : name;
        }

        return null;
    }

    private static void AddStoredMessage(PipBoyNetworkComponent net, PipBoyDirectMessage message)
    {
        net.Messages.Add(message);

        if (net.Messages.Count > PipBoyDirectMessage.MaxStored)
            net.Messages.RemoveRange(0, net.Messages.Count - PipBoyDirectMessage.MaxStored);
    }

    /// <summary>All stored direct messages between the card and one peer, oldest first.</summary>
    public List<PipBoyDirectMessage> GetMessagesWith(EntityUid card, uint peerNumber)
    {
        var result = new List<PipBoyDirectMessage>();
        if (!TryComp<PipBoyNetworkComponent>(card, out var net))
            return result;

        foreach (var message in net.Messages)
        {
            if (message.PeerNumber == peerNumber)
                result.Add(message);
        }

        return result;
    }

    /// <summary>When the newest direct message on the card was sent or received, or null if there is none.</summary>
    public TimeSpan? GetLastMessageTime(EntityUid card)
    {
        if (!TryComp<PipBoyNetworkComponent>(card, out var net) || net.Messages.Count == 0)
            return null;

        return net.Messages[^1].Timestamp;
    }

    #endregion

    #region Directory

    /// <summary>Get all visible PipBoy directory entries, filtering out Unknown/unnamed entries.</summary>
    public List<PipBoyDirectoryEntry> GetDirectory(uint excludeNumber)
    {
        var result = new List<PipBoyDirectoryEntry>();
        var query = EntityQueryEnumerator<PipBoyNetworkComponent>();
        while (query.MoveNext(out var uid, out var net))
        {
            if (net.Number is not { } number || number == excludeNumber || !net.IsVisible)
                continue;

            // #Misfits Add - Only show cards actually inserted into a Pip-Boy PDA.
            // #Cythisiax Edited - was "PdaUid == null" on the NanoChat card. When a card is removed from its Pip-Boy it disappears from the directory.
            if (!TryGetPipBoy(uid, out _))
                continue;

            var info = GetCardDisplayInfo(uid);

            // #Misfits Add - Skip entries with "Unknown" name or no proper owner name.
            // Only show player-operated PipBoys with actual ID card names.
            if (string.IsNullOrEmpty(info.Name) || info.Name == "Unknown")
                continue;

            result.Add(new PipBoyDirectoryEntry(number, info.Name, info.JobTitle,
                net.PresenceStatus, net.StatusMessage));
        }

        return result;
    }

    #endregion

    #region Location Tracking

    /// <summary>
    /// Gather world positions for contacts that share their location with us.
    /// </summary>
    public List<PipBoyTrackedLocation> GetContactLocations(Entity<PipBoyNetworkComponent> ent)
    {
        var locs = new List<PipBoyTrackedLocation>();
        foreach (var (num, contact) in ent.Comp.Contacts)
        {
            if (contact.Status != PipBoyContactStatus.Accepted || !contact.TheyShareLocation)
                continue;

            var cardUid = FindCardByNumber(num);
            if (cardUid == null)
                continue;

            // #Cythisiax Edited - was NanoChatCard.PdaUid
            if (!TryGetPipBoy(cardUid.Value, out var pda))
                continue;

            var worldPos = _transform.GetWorldPosition(pda);
            locs.Add(new PipBoyTrackedLocation(num, contact.Name, worldPos.X, worldPos.Y));
        }
        return locs;
    }

    /// <summary>
    /// Gather world positions for group members who opt in to map tracking in <paramref name="groupId"/>.
    /// </summary>
    public List<PipBoyTrackedLocation> GetGroupLocations(uint groupId, uint excludeNumber)
    {
        var locs = new List<PipBoyTrackedLocation>();
        if (!_groups.TryGetValue(groupId, out var group))
            return locs;

        foreach (var memberNum in group.Members)
        {
            if (memberNum == excludeNumber)
                continue;

            var cardUid = FindCardByNumber(memberNum);
            if (cardUid == null)
                continue;

            if (!TryComp<PipBoyNetworkComponent>(cardUid.Value, out var net))
                continue;

            // Check if this member opted in to map tracking for this group
            if (!net.Groups.TryGetValue(groupId, out var membership) || !membership.MapTrackingEnabled)
                continue;

            // #Cythisiax Edited - was NanoChatCard.PdaUid
            if (!TryGetPipBoy(cardUid.Value, out var pda))
                continue;

            var info = GetCardDisplayInfo(cardUid.Value);
            var worldPos = _transform.GetWorldPosition(pda);
            locs.Add(new PipBoyTrackedLocation(memberNum, info.Name, worldPos.X, worldPos.Y));
        }
        return locs;
    }

    #endregion

    #region Password

    /// <summary>Set or clear the PipBoy password.</summary>
    public void SetPassword(Entity<PipBoyNetworkComponent> ent, string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            ent.Comp.Password = null;
            ent.Comp.IsLocked = false;
        }
        else
        {
            ent.Comp.Password = password;
            ent.Comp.IsLocked = true;
        }
        Dirty(ent);
    }

    /// <summary>Attempt to unlock with a password. Returns true if successful.</summary>
    public bool TryUnlock(Entity<PipBoyNetworkComponent> ent, string attempt)
    {
        if (ent.Comp.Password == null)
            return true;

        if (ent.Comp.Password != attempt)
            return false;

        ent.Comp.IsLocked = false;
        Dirty(ent);
        return true;
    }

    /// <summary>Lock the PipBoy (only if a password is set).</summary>
    public void Lock(Entity<PipBoyNetworkComponent> ent)
    {
        if (ent.Comp.Password == null)
            return;

        ent.Comp.IsLocked = true;
        Dirty(ent);
    }

    #endregion

    #region SOS Beacon

    /// <summary>
    /// Broadcast an SOS beacon to all accepted contacts.
    /// Stores the alert on each contact's PipBoyNetworkComponent.
    /// </summary>
    public void BroadcastSos(uint senderNumber, string senderName, float x, float y)
    {
        var alert = new PipBoySosAlert(senderNumber, senderName, x, y, _timing.CurTime);
        var senderCard = FindCardByNumber(senderNumber);
        if (senderCard == null || !TryComp<PipBoyNetworkComponent>(senderCard.Value, out var senderNet))
            return;

        foreach (var (contactNum, contact) in senderNet.Contacts)
        {
            if (contact.Status != PipBoyContactStatus.Accepted)
                continue;

            var contactCard = FindCardByNumber(contactNum);
            if (contactCard == null || !TryComp<PipBoyNetworkComponent>(contactCard.Value, out var contactNet))
                continue;

            contactNet.SosAlerts.Add(alert);
            // Cap SOS history at 20
            if (contactNet.SosAlerts.Count > 20)
                contactNet.SosAlerts.RemoveRange(0, contactNet.SosAlerts.Count - 20);

            Dirty(contactCard.Value, contactNet);
        }
    }

    #endregion

    #region Group Waypoints

    /// <summary>Add a waypoint to a group at specified position.</summary>
    public bool AddGroupWaypoint(uint groupId, string label, float x, float y, string setByName)
    {
        if (!_groups.TryGetValue(groupId, out var group))
            return false;

        // Cap at 20 waypoints per group
        if (group.Waypoints.Count >= 20)
            return false;

        group.Waypoints.Add(new PipBoyWaypoint(label, x, y, setByName));
        return true;
    }

    /// <summary>Remove a waypoint from a group by index.</summary>
    public bool RemoveGroupWaypoint(uint groupId, int index)
    {
        if (!_groups.TryGetValue(groupId, out var group))
            return false;

        if (index < 0 || index >= group.Waypoints.Count)
            return false;

        group.Waypoints.RemoveAt(index);
        return true;
    }

    /// <summary>Get waypoints for a group.</summary>
    public List<PipBoyWaypoint> GetGroupWaypoints(uint groupId)
    {
        if (!_groups.TryGetValue(groupId, out var group))
            return new List<PipBoyWaypoint>();

        return group.Waypoints;
    }

    #endregion

    #region Contact Notes

    /// <summary>Set personal notes on a contact.</summary>
    public void SetContactNote(uint ownerNumber, uint targetNumber, string? notes)
    {
        var ownerCard = FindCardByNumber(ownerNumber);
        if (ownerCard == null || !TryComp<PipBoyNetworkComponent>(ownerCard.Value, out var ownerNet))
            return;

        if (!ownerNet.Contacts.TryGetValue(targetNumber, out var contact))
            return;

        ownerNet.Contacts[targetNumber] = contact with { Notes = notes };
        Dirty(ownerCard.Value, ownerNet);
    }

    #endregion

    #region Status

    /// <summary>Set presence status and optional status message.</summary>
    public void SetStatus(uint ownerNumber, PipBoyPresenceStatus status, string? statusMessage)
    {
        var card = FindCardByNumber(ownerNumber);
        if (card == null || !TryComp<PipBoyNetworkComponent>(card.Value, out var net))
            return;

        net.PresenceStatus = status;
        net.StatusMessage = statusMessage;
        Dirty(card.Value, net);
    }

    #endregion

    #region Encrypted Channels

    /// <summary>Set or clear group password.</summary>
    public bool SetGroupPassword(uint groupId, uint requesterNumber, string? password)
    {
        if (!_groups.TryGetValue(groupId, out var group))
            return false;

        // Only the creator can set/change the password
        if (group.CreatorNumber != requesterNumber)
            return false;

        group.Password = string.IsNullOrWhiteSpace(password) ? null : password;
        return true;
    }

    #endregion

    #region Dead Drops

    /// <summary>Create a dead drop at a world position.</summary>
    public uint CreateDeadDrop(uint senderNumber, string senderName, string content,
        MapId map, float x, float y, uint? targetNumber = null)
    {
        var id = _nextDeadDropId++;
        var drop = new PipBoyDeadDrop(id, senderNumber, senderName, content, x, y,
            _timing.CurTime, targetNumber);
        _deadDrops[id] = (drop, map);
        return id;
    }

    /// <summary>Collect (read and remove) a dead drop. It must be in reach and visible to the collector.</summary>
    public PipBoyDeadDrop? CollectDeadDrop(uint dropId, uint collectorNumber, MapId map, float x, float y)
    {
        if (!_deadDrops.TryGetValue(dropId, out var entry) || !CanSeeDrop(entry, collectorNumber, map, x, y))
            return null;

        _deadDrops.Remove(dropId);
        return entry.Drop;
    }

    /// <summary>Get all dead drops near a world position that are visible to a specific PipBoy number.</summary>
    public List<PipBoyDeadDrop> GetNearbyDeadDrops(MapId map, float x, float y, uint viewerNumber)
    {
        var result = new List<PipBoyDeadDrop>();
        foreach (var entry in _deadDrops.Values)
        {
            if (CanSeeDrop(entry, viewerNumber, map, x, y))
                result.Add(entry.Drop);
        }
        return result;
    }

    private static bool CanSeeDrop((PipBoyDeadDrop Drop, MapId Map) entry, uint viewerNumber, MapId map, float x, float y)
    {
        var drop = entry.Drop;

        if (entry.Map != map)
            return false;

        // Must be within pickup range
        var dx = drop.X - x;
        var dy = drop.Y - y;
        if (dx * dx + dy * dy > PipBoyDeadDrop.PickupRange * PipBoyDeadDrop.PickupRange)
            return false;

        // Must be visible to this viewer (public or targeted at them)
        if (drop.TargetNumber.HasValue && drop.TargetNumber.Value != viewerNumber)
            return false;

        // Don't show your own drops
        return drop.SenderNumber != viewerNumber;
    }

    #endregion

    #region Radio Relay

    /// <summary>
    /// Check if the given PDA/loader entity has active telecomm infrastructure.
    /// Used to gate group message delivery.
    /// </summary>
    public bool HasTelecommAccess(EntityUid loaderUid)
    {
        // Check if there's a powered telecomm server on the same station
        var query = EntityQueryEnumerator<TelecomServerComponent, ApcPowerReceiverComponent>();
        while (query.MoveNext(out _, out _, out var power))
        {
            if (power.Powered)
                return true;
        }
        return false;
    }

    #endregion

    #region Helpers

    /// <summary>Find the entity UID of the ID card with the given Pip-Boy number.</summary>
    public EntityUid? FindCardByNumber(uint number)
    {
        // #Cythisiax Edited - was a scan over NanoChatCardComponent, now a lookup in the number index
        if (_numbers.TryGetValue(number, out var uid) && !TerminatingOrDeleted(uid))
            return uid;

        return null;
    }

    /// <summary>
    /// #Cythisiax Added - works out which Pip-Boy an ID card sits in. This is what the NanoChat card's PdaUid used to say.
    /// True only if the card is in the ID slot of a PDA that has a Pip-Boy hub program installed.
    /// </summary>
    public bool TryGetPipBoy(EntityUid card, out EntityUid pda)
    {
        pda = default;

        if (!_container.TryGetContainingContainer((card, null, null), out var container))
            return false;

        var holder = container.Owner;
        if (!HasComp<PdaComponent>(holder) || !HasComp<CartridgeLoaderComponent>(holder))
            return false;

        foreach (var program in _cartridgeLoader.GetAllPrograms(holder))
        {
            if (!HasComp<PipBoyHubCartridgeComponent>(program))
                continue;

            pda = holder;
            return true;
        }

        return false;
    }

    /// <summary>Get display name and job title from an ID card entity.</summary>
    public (string Name, string? JobTitle) GetCardDisplayInfo(EntityUid uid)
    {
        if (TryComp<IdCardComponent>(uid, out var idCard))
            return (idCard.FullName ?? "Unknown", idCard.LocalizedJobTitle);
        return ("Unknown", null);
    }

    #endregion
}

public enum PipBoyCooldown : byte
{
    Message,
    ContactRequest,
    Sos,
}

/// <summary>Raised (broadcast) after a direct message is stored on both Pip-Boys.</summary>
[ByRefEvent]
public readonly record struct PipBoyDirectMessageSentEvent(
    EntityUid TargetCard,
    uint SenderNumber,
    uint TargetNumber,
    string SenderName,
    string Content);
