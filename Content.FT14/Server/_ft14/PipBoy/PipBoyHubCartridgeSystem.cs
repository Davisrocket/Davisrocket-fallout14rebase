// #Misfits Add - PipBoy Hub Cartridge System.
// Handles all UI messages for the PipBoy Hub cartridge (contacts, groups, directory, password,
// SOS beacon, waypoints, dead drops, encrypted channels, status, radio relay).
// #Cythisiax Edited - ported onto Wizden's shared CartridgeLoaderSystem. NanoChat is not ported, so messages go through
// PipBoyNetworkSystem.SendDirectMessage, the PDA is found through the ID card's container (PipBoyNetworkSystem.TryGetPipBoy),
// and pop-ups use CartridgeLoaderSystem.SendNotification (Wizden PdaSystem rings the PDA and prints the chat line).
using Content.Shared._ft14.PipBoy;
using Content.Shared.CartridgeLoader;
using Content.Shared.PDA;
using Robust.Shared.Timing;

namespace Content.Server._ft14.PipBoy;

public sealed partial class PipBoyHubCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridge = default!;
    [Dependency] private PipBoyNetworkSystem _network = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const int MaxNameLength = 42;
    private const int MaxPasswordLength = 32;
    private const int MaxNoteLength = 256;
    private const int MaxStatusLength = 64;
    private const int MaxWaypointLabelLength = 32;
    private const int NotificationMaxLength = 64; // #Misfits Add - max length for notification body text

    // #Misfits Add - Shared empty sentinels for UpdateUI's locked/no-card placeholder paths.
    // These replace ten per-call `new List/Dictionary` allocations that were executed on every
    // PipBoy UI refresh (roughly once per second per active user). They are never mutated —
    // the unlocked path reassigns the local variables to live collections returned from the
    // network system. With ~150 concurrent users this eliminates ~1500 allocations/sec.
    private static readonly Dictionary<uint, PipBoyContact> EmptyContacts = new();
    private static readonly List<PipBoyTrackedLocation> EmptyTrackedLocations = new();
    private static readonly List<PipBoyGroupInfo> EmptyGroups = new();
    private static readonly List<PipBoyGroupMessage> EmptyGroupMessages = new();
    private static readonly List<PipBoyWaypoint> EmptyWaypoints = new();
    private static readonly List<PipBoyDirectoryEntry> EmptyDirectory = new();
    private static readonly List<PipBoySosAlert> EmptySosAlerts = new();
    private static readonly List<PipBoyDeadDrop> EmptyDeadDrops = new();
    private static readonly List<PipBoyDirectMessage> EmptyMessages = new(); // #Cythisiax Added

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PipBoyHubCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<PipBoyHubCartridgeComponent, CartridgeMessageEvent>(OnMessage);
    }

    // Misfits Fix: card-reference sync only needs to run at low frequency;
    // contained-ID changes are user actions, not per-tick events.
    private float _cardSyncAccum;
    private const float CardSyncInterval = 0.5f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Misfits Fix: gate to 2 Hz (every 0.5 s) — card swaps are rare user actions.
        _cardSyncAccum += frameTime;
        if (_cardSyncAccum < CardSyncInterval)
            return;
        _cardSyncAccum -= CardSyncInterval;

        // Keep card references in sync (same pattern as NanoChatCartridgeSystem)
        var query = EntityQueryEnumerator<PipBoyHubCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var hub, out var cartridge))
        {
            if (cartridge.LoaderUid == null)
                continue;

            if (!TryComp<PdaComponent>(cartridge.LoaderUid, out var pda))
                continue;

            var newCard = pda.ContainedId;
            if (newCard == hub.Card)
                continue;

            hub.Card = newCard;
            UpdateUI((uid, hub), cartridge.LoaderUid.Value);
        }
    }

    // #Cythisiax Edited - Wizden raises CartridgeUiReadyEvent by ref with the loader as an Entity
    private void OnUiReady(EntityUid uid, PipBoyHubCartridgeComponent comp, ref CartridgeUiReadyEvent args)
    {
        UpdateUI((uid, comp), args.Loader.Owner);
    }

    // #Cythisiax Edited - CartridgeMessageEvent is a plain class event in Wizden, so it is handled by value (no ref, no Entity<T>)
    private void OnMessage(EntityUid uid, PipBoyHubCartridgeComponent comp, CartridgeMessageEvent args)
    {
        if (args is not PipBoyHubUiMessageEvent msg)
            return;

        var ent = new Entity<PipBoyHubCartridgeComponent>(uid, comp);

        if (!GetCard(GetEntity(args.LoaderUid), out var cardUid, out var netComp))
            return;

        // #Misfits Fix - Enforce the lock server-side. When the Pip-Boy is locked, the ONLY
        // permitted action is attempting to unlock with the password. All other messages
        // (removing/changing the password, contacts, groups, directory, SOS, dead drops,
        // status, etc.) are rejected while locked. Previously any client could send
        // PasswordSet("") to clear the password and unlock a Pip-Boy without knowing it
        // (e.g. by opening the Settings program on a handed-over Pip-Boy and using the
        // Remove Password action), so the lock was purely cosmetic and trivially bypassed.
        if (netComp.IsLocked && msg.Type != PipBoyHubMessageType.PasswordUnlock)
            return;

        // #Cythisiax Edited - the number lives on PipBoyNetworkComponent now (was NanoChatCardComponent.Number)
        var ownNumber = _network.EnsureNumber(cardUid, netComp);

        switch (msg.Type)
        {
            // ── Contacts ──
            case PipBoyHubMessageType.ContactAdd:
                HandleContactAdd(ownNumber, msg);
                break;
            case PipBoyHubMessageType.ContactAccept:
                HandleContactAccept(ownNumber, msg);
                break;
            case PipBoyHubMessageType.ContactReject:
                HandleContactReject(ownNumber, msg);
                break;
            case PipBoyHubMessageType.ContactToggleLocation:
                HandleContactToggleLocation(ownNumber, msg);
                break;
            case PipBoyHubMessageType.ContactSendMessage:
                HandleContactSendMessage(cardUid, ownNumber, msg);
                break;

            // ── Groups ──
            case PipBoyHubMessageType.GroupCreate:
                HandleGroupCreate(cardUid, netComp, ownNumber, msg);
                break;
            case PipBoyHubMessageType.GroupJoin:
                HandleGroupJoin(cardUid, netComp, ownNumber, msg);
                break;
            case PipBoyHubMessageType.GroupLeave:
                HandleGroupLeave(ent, cardUid, netComp, ownNumber, msg);
                break;
            case PipBoyHubMessageType.GroupToggleMapTracking:
                HandleGroupToggleMapTracking(cardUid, netComp, msg);
                break;
            case PipBoyHubMessageType.GroupSendMessage:
                HandleGroupSendMessage(ownNumber, cardUid, msg, GetEntity(args.LoaderUid));
                break;
            case PipBoyHubMessageType.GroupSelect:
                HandleGroupSelect(ent, msg);
                break;
            case PipBoyHubMessageType.GroupAddWaypoint:
                HandleGroupAddWaypoint(cardUid, ownNumber, msg);
                break;
            case PipBoyHubMessageType.GroupRemoveWaypoint:
                HandleGroupRemoveWaypoint(msg);
                break;
            case PipBoyHubMessageType.GroupSetPassword:
                HandleGroupSetPassword(ownNumber, msg);
                break;

            // ── Directory ──
            case PipBoyHubMessageType.DirectoryToggleVisibility:
                HandleToggleVisibility(cardUid, netComp);
                break;
            case PipBoyHubMessageType.DirectorySendMessage:
                HandleDirectorySendMessage(cardUid, ownNumber, msg);
                break;

            // ── Password / Lock ──
            case PipBoyHubMessageType.PasswordSet:
                HandlePasswordSet(cardUid, netComp, msg);
                break;
            case PipBoyHubMessageType.PasswordUnlock:
                HandlePasswordUnlock(cardUid, netComp, msg);
                break;
            case PipBoyHubMessageType.Lock:
                _network.Lock((cardUid, netComp));
                break;

            // ── SOS ──
            case PipBoyHubMessageType.SosBeacon:
                HandleSosBeacon(cardUid, ownNumber);
                break;

            // ── Status ──
            case PipBoyHubMessageType.SetStatus:
                HandleSetStatus(ownNumber, msg);
                break;

            // ── Dead Drops ──
            case PipBoyHubMessageType.DeadDropCreate:
                HandleDeadDropCreate(cardUid, ownNumber, msg);
                break;
            case PipBoyHubMessageType.DeadDropCollect:
                HandleDeadDropCollect(ownNumber, msg);
                break;

            // ── Contact Notes ──
            case PipBoyHubMessageType.ContactSetNote:
                HandleContactSetNote(ownNumber, msg);
                break;
        }

        UpdateUI(ent, GetEntity(args.LoaderUid));
    }

    #region Handlers

    private void HandleContactAdd(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        if (!_network.SendContactRequest(ownNumber, msg.TargetNumber.Value))
            return;

        // #Misfits Add - Notify the target that they have an incoming contact request
        var targetCard = _network.FindCardByNumber(msg.TargetNumber.Value);
        var senderCard = _network.FindCardByNumber(ownNumber);
        if (targetCard != null && senderCard != null)
        {
            var senderInfo = _network.GetCardDisplayInfo(senderCard.Value);
            NotifyCardHolder(targetCard.Value,
                Loc.GetString("pipboy-notif-contact-request-title"),
                Loc.GetString("pipboy-notif-contact-request-body", ("sender", senderInfo.Name)));
        }
    }

    private void HandleContactAccept(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        _network.AcceptContactRequest(ownNumber, msg.TargetNumber.Value);
    }

    private void HandleContactReject(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        _network.RemoveContact(ownNumber, msg.TargetNumber.Value);
    }

    private void HandleContactToggleLocation(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        _network.ToggleLocationSharing(ownNumber, msg.TargetNumber.Value);
    }

    /// <summary>Send a quick message to a contact.</summary>
    // #Cythisiax Edited - was stored through NanoChat, now through PipBoyNetworkSystem.SendDirectMessage
    private void HandleContactSendMessage(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null || string.IsNullOrWhiteSpace(msg.Content) || ownNumber == 0)
            return;

        var content = msg.Content.Trim();
        if (content.Length > PipBoyDirectMessage.MaxContentLength)
            content = content[..PipBoyDirectMessage.MaxContentLength];

        if (!_network.SendDirectMessage(ownNumber, msg.TargetNumber.Value, content))
            return;

        // #Misfits Add - Notify recipient of incoming message
        var targetCard = _network.FindCardByNumber(msg.TargetNumber.Value);
        if (targetCard != null)
        {
            var senderInfo = _network.GetCardDisplayInfo(cardUid);
            NotifyCardHolder(targetCard.Value,
                Loc.GetString("pipboy-notif-message-title", ("sender", senderInfo.Name)),
                Truncate(content, NotificationMaxLength));
        }
    }

    private void HandleGroupCreate(EntityUid cardUid, PipBoyNetworkComponent netComp, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (string.IsNullOrWhiteSpace(msg.Content))
            return;

        // #Misfits Change - Support custom group ID: content format is "name\0customId"
        var content = msg.Content;
        uint customId = 0;
        var separatorIdx = content.IndexOf('\0');
        if (separatorIdx >= 0)
        {
            var idPart = content[(separatorIdx + 1)..];
            uint.TryParse(idPart, out customId);
            content = content[..separatorIdx];
        }

        var name = content.Trim();
        if (name.Length > MaxNameLength)
            name = name[..MaxNameLength];

        uint groupId;
        if (customId > 0)
        {
            groupId = _network.CreateGroupWithId(customId, name, ownNumber);
            if (groupId == 0)
                return; // ID already taken, silently fail
        }
        else
        {
            groupId = _network.CreateGroup(name, ownNumber);
        }

        netComp.Groups[groupId] = new PipBoyGroupMembership(groupId, name);
        Dirty(cardUid, netComp);
    }

    private void HandleGroupJoin(EntityUid cardUid, PipBoyNetworkComponent netComp, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null)
            return;

        if (!_network.JoinGroup(msg.GroupId.Value, ownNumber, msg.Content))
            return;

        var group = _network.GetGroup(msg.GroupId.Value);
        if (group == null)
            return;

        netComp.Groups[msg.GroupId.Value] = new PipBoyGroupMembership(msg.GroupId.Value, group.GroupName);
        Dirty(cardUid, netComp);
    }

    private void HandleGroupLeave(Entity<PipBoyHubCartridgeComponent> ent, EntityUid cardUid, PipBoyNetworkComponent netComp, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null)
            return;

        _network.LeaveGroup(msg.GroupId.Value, ownNumber);
        netComp.Groups.Remove(msg.GroupId.Value);
        Dirty(cardUid, netComp);

        // #Misfits Add - Clear selection if we left the currently selected group
        if (ent.Comp.SelectedGroupId == msg.GroupId)
            ent.Comp.SelectedGroupId = null;
    }

    private void HandleGroupToggleMapTracking(EntityUid cardUid, PipBoyNetworkComponent netComp, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null || !netComp.Groups.TryGetValue(msg.GroupId.Value, out var membership))
            return;

        netComp.Groups[msg.GroupId.Value] = membership with { MapTrackingEnabled = !membership.MapTrackingEnabled };
        Dirty(cardUid, netComp);
    }

    private void HandleGroupSendMessage(uint ownNumber, EntityUid cardUid, PipBoyHubUiMessageEvent msg, EntityUid loaderUid)
    {
        if (msg.GroupId == null || string.IsNullOrWhiteSpace(msg.Content))
            return;

        // Radio relay: log whether telecomm is available (informational, does not block messaging)
        // In the wasteland, PipBoy-to-PipBoy group chat works peer-to-peer without infrastructure.

        var content = msg.Content.Trim();
        if (content.Length > PipBoyGroupMessage.MaxContentLength)
            content = content[..PipBoyGroupMessage.MaxContentLength];

        var info = _network.GetCardDisplayInfo(cardUid);
        var groupMsg = new PipBoyGroupMessage(_timing.CurTime, content, ownNumber, info.Name);
        _network.AddGroupMessage(msg.GroupId.Value, groupMsg);

        // #Misfits Add - Notify all other group members of the new message
        var group = _network.GetGroup(msg.GroupId.Value);
        if (group != null)
        {
            foreach (var memberNum in group.Members)
            {
                if (memberNum == ownNumber)
                    continue; // don't notify the sender

                var memberCard = _network.FindCardByNumber(memberNum);
                if (memberCard != null)
                {
                    NotifyCardHolder(memberCard.Value,
                        Loc.GetString("pipboy-notif-group-message-title", ("group", group.GroupName)),
                        Loc.GetString("pipboy-notif-group-message-body", ("sender", info.Name), ("message", Truncate(content, NotificationMaxLength))));
                }
            }
        }

        // Trigger UI update for all group members who have the hub open
        UpdateUIForGroupMembers(msg.GroupId.Value);
    }

    private void HandleGroupSelect(Entity<PipBoyHubCartridgeComponent> ent, PipBoyHubUiMessageEvent msg)
    {
        ent.Comp.SelectedGroupId = msg.GroupId;
    }

    private void HandleToggleVisibility(EntityUid cardUid, PipBoyNetworkComponent netComp)
    {
        netComp.IsVisible = !netComp.IsVisible;
        Dirty(cardUid, netComp);
    }

    /// <summary>Send a message to someone from the directory.</summary>
    private void HandleDirectorySendMessage(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        // Reuse the contact send message logic
        HandleContactSendMessage(cardUid, ownNumber, msg);
    }

    private void HandlePasswordSet(EntityUid cardUid, PipBoyNetworkComponent netComp, PipBoyHubUiMessageEvent msg)
    {
        var password = msg.Content?.Trim();
        if (password != null && password.Length > MaxPasswordLength)
            password = password[..MaxPasswordLength];

        _network.SetPassword((cardUid, netComp), string.IsNullOrEmpty(password) ? null : password);
    }

    private void HandlePasswordUnlock(EntityUid cardUid, PipBoyNetworkComponent netComp, PipBoyHubUiMessageEvent msg)
    {
        if (string.IsNullOrEmpty(msg.Content))
            return;

        _network.TryUnlock((cardUid, netComp), msg.Content);
    }

    private void HandleGroupAddWaypoint(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null || string.IsNullOrWhiteSpace(msg.Content))
            return;

        var label = msg.Content.Trim();
        if (label.Length > MaxWaypointLabelLength)
            label = label[..MaxWaypointLabelLength];

        // Use the PDA's world position as the waypoint coordinates
        // #Cythisiax Edited - was NanoChatCard.PdaUid
        if (!_network.TryGetPipBoy(cardUid, out var pda))
            return;

        var pos = _transform.GetWorldPosition(pda);
        var info = _network.GetCardDisplayInfo(cardUid);
        _network.AddGroupWaypoint(msg.GroupId.Value, label, pos.X, pos.Y, info.Name);
    }

    private void HandleGroupRemoveWaypoint(PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null || string.IsNullOrEmpty(msg.Content))
            return;

        if (int.TryParse(msg.Content, out var index))
            _network.RemoveGroupWaypoint(msg.GroupId.Value, index);
    }

    private void HandleGroupSetPassword(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null)
            return;

        var password = msg.Content?.Trim();
        if (password != null && password.Length > MaxPasswordLength)
            password = password[..MaxPasswordLength];

        _network.SetGroupPassword(msg.GroupId.Value, ownNumber, string.IsNullOrEmpty(password) ? null : password);
    }

    private void HandleSosBeacon(EntityUid cardUid, uint ownNumber)
    {
        // #Cythisiax Edited - was NanoChatCard.PdaUid
        if (!_network.TryGetPipBoy(cardUid, out var pda))
            return;

        var info = _network.GetCardDisplayInfo(cardUid);
        var pos = _transform.GetWorldPosition(pda);
        _network.BroadcastSos(ownNumber, info.Name, pos.X, pos.Y);

        // #Misfits Add - Notify all contacts that an SOS was sent
        if (TryComp<PipBoyNetworkComponent>(cardUid, out var net))
        {
            foreach (var (contactNum, contact) in net.Contacts)
            {
                if (contact.Status != PipBoyContactStatus.Accepted)
                    continue;

                var contactCard = _network.FindCardByNumber(contactNum);
                if (contactCard != null)
                {
                    NotifyCardHolder(contactCard.Value,
                        Loc.GetString("pipboy-notif-sos-title"),
                        Loc.GetString("pipboy-notif-sos-body", ("sender", info.Name), ("x", $"{pos.X:F0}"), ("y", $"{pos.Y:F0}")));
                }
            }
        }
    }

    private void HandleSetStatus(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        var status = PipBoyPresenceStatus.Available;
        string? statusMessage = null;

        if (!string.IsNullOrEmpty(msg.Content))
        {
            var parts = msg.Content.Split('|', 2);
            if (parts.Length >= 1 && byte.TryParse(parts[0], out var statusByte) &&
                Enum.IsDefined(typeof(PipBoyPresenceStatus), statusByte))
            {
                status = (PipBoyPresenceStatus) statusByte;
            }

            if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
            {
                statusMessage = parts[1].Trim();
                if (statusMessage.Length > MaxStatusLength)
                    statusMessage = statusMessage[..MaxStatusLength];
            }
        }

        _network.SetStatus(ownNumber, status, statusMessage);
    }

    private void HandleDeadDropCreate(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (string.IsNullOrWhiteSpace(msg.Content))
            return;

        // #Cythisiax Edited - was NanoChatCard.PdaUid
        if (!_network.TryGetPipBoy(cardUid, out var pda))
            return;

        var content = msg.Content.Trim();
        if (content.Length > PipBoyDeadDrop.MaxContentLength)
            content = content[..PipBoyDeadDrop.MaxContentLength];

        var info = _network.GetCardDisplayInfo(cardUid);
        var pos = _transform.GetWorldPosition(pda);
        _network.CreateDeadDrop(ownNumber, info.Name, content, pos.X, pos.Y, msg.TargetNumber);
    }

    private void HandleDeadDropCollect(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (string.IsNullOrEmpty(msg.Content))
            return;

        if (uint.TryParse(msg.Content, out var dropId))
            _network.CollectDeadDrop(dropId, ownNumber);
    }

    private void HandleContactSetNote(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        var notes = msg.Content?.Trim();
        if (notes != null && notes.Length > MaxNoteLength)
            notes = notes[..MaxNoteLength];

        _network.SetContactNote(ownNumber, msg.TargetNumber.Value,
            string.IsNullOrWhiteSpace(notes) ? null : notes);
    }

    #endregion

    #region UI

    /// <summary>Update UI for all members of a group who have the hub cartridge active.</summary>
    private void UpdateUIForGroupMembers(uint groupId)
    {
        var group = _network.GetGroup(groupId);
        if (group == null)
            return;

        var query = EntityQueryEnumerator<PipBoyHubCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var hub, out var cartridge))
        {
            if (cartridge.LoaderUid == null || hub.Card == null)
                continue;

            // #Cythisiax Edited - was NanoChatCardComponent.Number
            if (_network.GetNumber(hub.Card.Value) is not { } number)
                continue;

            if (!group.Members.Contains(number))
                continue;

            UpdateUI((uid, hub), cartridge.LoaderUid.Value);
        }
    }

    private bool GetCard(EntityUid loaderUid,
        out EntityUid cardUid,
        out PipBoyNetworkComponent netComp)
    {
        cardUid = default;
        netComp = default!;

        // #Cythisiax Edited - the ID card only needs PipBoyNetworkComponent (was NanoChatCardComponent too)
        if (!TryComp<PdaComponent>(loaderUid, out var pda) ||
            pda.ContainedId == null ||
            !TryComp<PipBoyNetworkComponent>(pda.ContainedId, out var nc))
            return false;

        cardUid = pda.ContainedId.Value;
        netComp = nc;
        return true;
    }

    private void UpdateUI(Entity<PipBoyHubCartridgeComponent> ent, EntityUid loader)
    {
        // #Cythisiax Added - UpdateCartridgeUiState writes into the PDA's one UI state slot, so only the program on screen may
        // do it. Otherwise one of the four Pip-Boy programs (or another cartridge) would knock the loader's own state out.
        if (!TryComp<CartridgeLoaderComponent>(loader, out var loaderComp) || loaderComp.ActiveProgram != ent.Owner)
            return;

        uint ownNumber = 0;
        var hasPassword = false;
        var isLocked = false;
        var isVisible = true;
        // #Misfits Tweak - Start with shared empty sentinels; each field is reassigned to a
        // live collection in the unlocked-card path. This avoids ten `new` allocations per
        // UI refresh (see Empty* sentinel block above).
        Dictionary<uint, PipBoyContact> contacts = EmptyContacts;
        List<PipBoyTrackedLocation> contactLocs = EmptyTrackedLocations;
        List<PipBoyGroupInfo> groups = EmptyGroups;
        List<PipBoyGroupMessage> groupMessages = EmptyGroupMessages;
        List<PipBoyTrackedLocation> groupLocs = EmptyTrackedLocations;
        List<PipBoyWaypoint> groupWaypoints = EmptyWaypoints;
        List<PipBoyDirectoryEntry> directory = EmptyDirectory;
        List<PipBoySosAlert> sosAlerts = EmptySosAlerts;
        var presenceStatus = PipBoyPresenceStatus.Available;
        string? statusMessage = null;
        List<PipBoyDeadDrop> nearbyDeadDrops = EmptyDeadDrops;
        var hasRadioConnection = false;

        // #Misfits Fix - Resolve the card directly from the loader's PDA first so the
        // lock/password state is correct even before the periodic card-sync tick has run
        // (e.g. a friend opening the Settings program on a freshly handed-over locked
        // Pip-Boy). Falls back to the cached Card reference kept in sync by Update(), and
        // opportunistically refreshes that cache. Without this, a stale/null cache could
        // push an IsLocked=false state and let the client render the unlocked Settings
        // panel (with the Remove Password button) on a locked Pip-Boy.
        var cardEntity = ent.Comp.Card;
        if (TryComp<PdaComponent>(loader, out var pda) && pda.ContainedId is { } containedId)
            cardEntity = containedId;

        var messages = EmptyMessages; // #Cythisiax Added

        if (cardEntity is { } resolvedCard &&
            TryComp<PipBoyNetworkComponent>(resolvedCard, out var net))
        {
            // #Misfits Fix - Opportunistically refresh the cached card reference.
            ent.Comp.Card = resolvedCard;

            // #Cythisiax Edited - the number lives on PipBoyNetworkComponent now (was NanoChatCardComponent.Number)
            ownNumber = _network.EnsureNumber(resolvedCard, net);
            hasPassword = net.Password != null;
            isLocked = net.IsLocked;
            isVisible = net.IsVisible;
            contacts = net.Contacts;
            presenceStatus = net.PresenceStatus;
            statusMessage = net.StatusMessage;
            sosAlerts = net.SosAlerts;

            if (!isLocked)
            {
                contactLocs = _network.GetContactLocations((ent.Comp.Card.Value, net));
                groups = _network.GetGroupsForMember(ownNumber, net.Groups);
                directory = _network.GetDirectory(ownNumber);
                hasRadioConnection = _network.HasTelecommAccess(loader);
                messages = net.Messages; // #Cythisiax Added

                // Group messages, tracking, and waypoints for the selected group
                if (ent.Comp.SelectedGroupId != null)
                {
                    var groupData = _network.GetGroup(ent.Comp.SelectedGroupId.Value);
                    if (groupData != null)
                    {
                        groupMessages = groupData.Messages;
                        groupLocs = _network.GetGroupLocations(ent.Comp.SelectedGroupId.Value, ownNumber);
                        groupWaypoints = _network.GetGroupWaypoints(ent.Comp.SelectedGroupId.Value);
                    }
                }

                // Dead drops near the PDA's position
                // #Cythisiax Edited - the loader is the Pip-Boy itself (was NanoChatCard.PdaUid)
                {
                    var pos = _transform.GetWorldPosition(loader);
                    nearbyDeadDrops = _network.GetNearbyDeadDrops(pos.X, pos.Y, ownNumber);

                    // #Misfits Add - Notify player about newly detected dead drops
                    foreach (var drop in nearbyDeadDrops)
                    {
                        if (ent.Comp.NotifiedDeadDropIds.Add(drop.Id))
                        {
                            NotifyCardHolder(ent.Comp.Card.Value,
                                Loc.GetString("pipboy-notif-dead-drop-title"),
                                Loc.GetString("pipboy-notif-dead-drop-body", ("sender", drop.SenderName)));
                        }
                    }
                }
            }
        }

        var state = new PipBoyHubUiState(
            ownNumber,
            hasPassword,
            isLocked,
            isVisible,
            contacts,
            contactLocs,
            groups,
            groupMessages,
            ent.Comp.SelectedGroupId,
            groupLocs,
            directory,
            groupWaypoints,
            sosAlerts,
            presenceStatus,
            statusMessage,
            nearbyDeadDrops,
            hasRadioConnection,
            messages); // #Cythisiax Added - direct message log

        _cartridge.UpdateCartridgeUiState(loader, state);
    }

    // #Misfits Fix - Send a PDA notification directly to the player holding the PDA.
    // #Cythisiax Changed - was private, the bunker computer needs it to pop up messages on pip-boys
    // #Cythisiax Edited - the hand-written ringer + chat code is gone: CartridgeLoaderSystem.SendNotification raises
    // CartridgeLoaderNotificationSentEvent on the PDA and Wizden's PdaSystem rings it and prints the chat line to the holder.
    public void NotifyCardHolder(EntityUid cardUid, string header, string body)
    {
        if (!_network.TryGetPipBoy(cardUid, out var pda))
            return;

        _cartridge.SendNotification(pda, header, body);
    }

    // #Misfits Add - Truncate a string for notification display.
    private static string Truncate(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..maxLength] + " [...]";
    }

    #endregion
}
