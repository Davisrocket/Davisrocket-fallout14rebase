// #Misfits Add - PipBoy Hub Cartridge System.
// Handles all UI messages for the PipBoy Hub cartridge (contacts, groups, directory, password,
// SOS beacon, waypoints, dead drops, encrypted channels, status, radio relay).
// #Cythisiax Edited - ported onto Wizden's shared CartridgeLoaderSystem. Every direct message goes through
// PipBoyNetworkSystem.SendDirectMessage (the messenger, contacts, directory and bunker computers share one log),
// the PDA is found through the ID card's container (PipBoyNetworkSystem.TryGetPipBoy),
// and pop-ups use CartridgeLoaderSystem.SendNotification (Wizden PdaSystem rings the PDA and prints the chat line).
using Content.Server.Administration.Logs;
using Content.Shared._ft14.PipBoy;
using Content.Shared.CartridgeLoader;
using Content.Shared.Database;
using Content.Shared.PDA;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ft14.PipBoy;

public sealed partial class PipBoyHubCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridge = default!;
    [Dependency] private PipBoyNetworkSystem _network = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;

    private const int MaxNameLength = 42;
    private const uint MaxCustomGroupId = 999_999;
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

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PipBoyHubCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<PipBoyHubCartridgeComponent, CartridgeMessageEvent>(OnMessage);
        SubscribeLocalEvent<CartridgeLoaderComponent, BoundUIOpenedEvent>(OnLoaderOpened);
        SubscribeLocalEvent<PipBoyDirectMessageSentEvent>(OnDirectMessage);
    }

    private void OnLoaderOpened(Entity<CartridgeLoaderComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(ent.Comp.UiKey))
            SendNumber(ent.Owner, args.Actor);
    }

    // The home screen's number. Sent to the viewer alone so a hidden Pip-Boy's number stays hidden.
    private void SendNumber(EntityUid loader, EntityUid actor)
    {
        if (!TryComp<PdaComponent>(loader, out var pda) ||
            pda.ContainedId is not { } card ||
            _network.GetNumber(card) is not { } number)
            return;

        RaiseNetworkEvent(new PipBoyNumberEvent
        {
            Loader = GetNetEntity(loader),
            Card = GetNetEntity(card),
            Number = number,
        }, actor);
    }

    private void SetCard(Entity<PipBoyHubCartridgeComponent> ent, EntityUid? card, Entity<CartridgeLoaderComponent> loader)
    {
        if (ent.Comp.Card == card)
            return;

        ent.Comp.Card = card;
        ent.Comp.CurrentChat = null;
        ent.Comp.SendFailed = false;

        foreach (var actor in _ui.GetActors(loader.Owner, loader.Comp.UiKey))
        {
            SendNumber(loader.Owner, actor);
        }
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

            if (!TryComp<PdaComponent>(cartridge.LoaderUid, out var pda) ||
                !TryComp<CartridgeLoaderComponent>(cartridge.LoaderUid, out var loader))
                continue;

            var newCard = pda.ContainedId;
            if (newCard == hub.Card)
                continue;

            SetCard((uid, hub), newCard, (cartridge.LoaderUid.Value, loader));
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
        ent.Comp.SendFailed = false;

        switch (msg.Type)
        {
            // ── Contacts ──
            case PipBoyHubMessageType.ContactAdd:
                HandleContactAdd(cardUid, ownNumber, msg);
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
                HandleGroupSendMessage(ownNumber, cardUid, msg);
                break;
            case PipBoyHubMessageType.GroupSelect:
                HandleGroupSelect(ent, ownNumber, msg);
                break;
            case PipBoyHubMessageType.GroupAddWaypoint:
                HandleGroupAddWaypoint(cardUid, ownNumber, msg);
                break;
            case PipBoyHubMessageType.GroupRemoveWaypoint:
                HandleGroupRemoveWaypoint(ownNumber, msg);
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
                HandleDeadDropCollect(cardUid, ownNumber, msg);
                break;

            // ── Contact Notes ──
            case PipBoyHubMessageType.ContactSetNote:
                HandleContactSetNote(ownNumber, msg);
                break;

            // ── Messenger ──
            case PipBoyHubMessageType.ChatNew:
                HandleChatNew(ent, netComp, ownNumber, msg);
                break;
            case PipBoyHubMessageType.ChatSelect:
                HandleChatSelect(ent, netComp, msg);
                break;
            case PipBoyHubMessageType.ChatEdit:
                HandleChatEdit(netComp, msg);
                break;
            case PipBoyHubMessageType.ChatDelete:
                HandleChatDelete(ent, netComp, ownNumber, msg);
                break;
            case PipBoyHubMessageType.ChatMute:
                netComp.MessagesMuted = !netComp.MessagesMuted;
                break;
            case PipBoyHubMessageType.ChatSend:
                HandleChatSend(ent, cardUid, netComp, ownNumber, msg);
                break;
        }

        UpdateUI(ent, GetEntity(args.LoaderUid));
    }

    #region Handlers

    private void HandleContactAdd(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null || !_network.TryCooldown(cardUid, PipBoyCooldown.ContactRequest))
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

        RefreshCardUi(msg.TargetNumber.Value);
    }

    private void HandleContactAccept(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        if (_network.AcceptContactRequest(ownNumber, msg.TargetNumber.Value))
            RefreshCardUi(msg.TargetNumber.Value);
    }

    private void HandleContactReject(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        _network.RemoveContact(ownNumber, msg.TargetNumber.Value);
        RefreshCardUi(msg.TargetNumber.Value);
    }

    private void HandleContactToggleLocation(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null)
            return;

        _network.ToggleLocationSharing(ownNumber, msg.TargetNumber.Value);
        RefreshCardUi(msg.TargetNumber.Value);
    }

    /// <summary>Send a direct message. Pop-ups and screen refreshes happen in OnDirectMessage.</summary>
    private void HandleContactSendMessage(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber == null || ownNumber == 0 ||
            Cut(msg.Content, PipBoyDirectMessage.MaxContentLength) is not { } content ||
            !_network.TryCooldown(cardUid, PipBoyCooldown.Message))
            return;

        _network.SendDirectMessage(ownNumber, msg.TargetNumber.Value, content, msg.Actor);
    }

    // Runs for every direct message, whichever program or bunker computer sent it.
    private void OnDirectMessage(ref PipBoyDirectMessageSentEvent args)
    {
        if (TryComp<PipBoyNetworkComponent>(args.TargetCard, out var net))
        {
            if (!net.IsLocked && IsViewingChat(args.TargetCard, args.SenderNumber))
            {
                _network.MarkChatRead(net, args.SenderNumber);
            }
            else if (!net.MessagesMuted)
            {
                NotifyCardHolder(args.TargetCard,
                    Loc.GetString("pipboy-notif-message-title", ("sender", FormattedMessage.EscapeText(args.SenderName))),
                    Truncate(args.Content, NotificationMaxLength));
            }
        }

        RefreshCardUi(args.SenderNumber);
        RefreshCardUi(args.TargetNumber);
    }

    private bool IsViewingChat(EntityUid card, uint peer)
    {
        return _network.TryGetPipBoy(card, out var pda) &&
               TryComp<CartridgeLoaderComponent>(pda, out var loader) &&
               TryComp<PipBoyHubCartridgeComponent>(loader.ActiveProgram, out var hub) &&
               hub.Card == card &&
               hub.CurrentChat == peer &&
               _ui.IsUiOpen(pda, loader.UiKey);
    }

    /// <summary>Redraws the Pip-Boy holding this number, after someone else changed something it shows.</summary>
    public void RefreshCardUi(uint number)
    {
        if (_network.FindCardByNumber(number) is not { } card ||
            !_network.TryGetPipBoy(card, out var pda) ||
            !TryComp<CartridgeLoaderComponent>(pda, out var loader) ||
            loader.ActiveProgram is not { } program ||
            !TryComp<PipBoyHubCartridgeComponent>(program, out var hub))
            return;

        UpdateUI((program, hub), pda);
    }

    private void RefreshGroupUi(uint groupId)
    {
        if (_network.GetGroup(groupId) is not { } group)
            return;

        foreach (var member in group.Members)
        {
            RefreshCardUi(member);
        }
    }

    private void HandleChatNew(Entity<PipBoyHubCartridgeComponent> ent, PipBoyNetworkComponent netComp, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber is not { } number || number == ownNumber ||
            Cut(msg.Content, PipBoyChat.MaxNameLength) is not { } name)
            return;

        if (_network.FindCardByNumber(number) == null)
        {
            ent.Comp.SendFailed = true;
            return;
        }

        if (!_network.HasChat(netComp, number) && _network.GetChats(netComp).Count >= PipBoyChat.MaxChats)
            return;

        var chat = netComp.Chats.GetValueOrDefault(number);
        chat.Name = name;
        chat.JobTitle = Cut(msg.Job, PipBoyChat.MaxJobLength);
        netComp.Chats[number] = chat;
        ent.Comp.CurrentChat = number;
    }

    private void HandleChatSelect(Entity<PipBoyHubCartridgeComponent> ent, PipBoyNetworkComponent netComp, PipBoyHubUiMessageEvent msg)
    {
        ent.Comp.CurrentChat = null;
        if (msg.TargetNumber is not { } number || !_network.HasChat(netComp, number))
            return;

        ent.Comp.CurrentChat = number;
        _network.MarkChatRead(netComp, number);
    }

    private void HandleChatEdit(PipBoyNetworkComponent netComp, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber is not { } number || !_network.HasChat(netComp, number) ||
            Cut(msg.Content, PipBoyChat.MaxNameLength) is not { } name)
            return;

        var chat = netComp.Chats.GetValueOrDefault(number);
        chat.Name = name;
        chat.JobTitle = Cut(msg.Job, PipBoyChat.MaxJobLength);
        netComp.Chats[number] = chat;
        _network.TrimChats(netComp, number);
    }

    private void HandleChatDelete(Entity<PipBoyHubCartridgeComponent> ent, PipBoyNetworkComponent netComp, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber is not { } number || !_network.HasChat(netComp, number))
            return;

        _network.DeleteChat(netComp, number);
        if (ent.Comp.CurrentChat == number)
            ent.Comp.CurrentChat = null;

        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(msg.Actor):user} deleted the Pip-Boy chat between #{ownNumber} and #{number}");
    }

    private void HandleChatSend(Entity<PipBoyHubCartridgeComponent> ent, EntityUid cardUid, PipBoyNetworkComponent netComp, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.TargetNumber is not { } number || !_network.HasChat(netComp, number))
            return;

        if (_network.FindCardByNumber(number) == null)
        {
            ent.Comp.SendFailed = true;
            return;
        }

        HandleContactSendMessage(cardUid, ownNumber, msg);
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

        if (customId > MaxCustomGroupId)
            return;

        if (Cut(content, MaxNameLength) is not { } name)
            return;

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

        if (!_network.JoinGroup(msg.GroupId.Value, ownNumber, PipBoyNetworkSystem.NormalizePassword(msg.Content)))
            return;

        var group = _network.GetGroup(msg.GroupId.Value);
        if (group == null)
            return;

        netComp.Groups[msg.GroupId.Value] = new PipBoyGroupMembership(msg.GroupId.Value, group.GroupName);
        Dirty(cardUid, netComp);
        RefreshGroupUi(msg.GroupId.Value);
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

        RefreshGroupUi(msg.GroupId.Value);
    }

    private void HandleGroupToggleMapTracking(EntityUid cardUid, PipBoyNetworkComponent netComp, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null || !netComp.Groups.TryGetValue(msg.GroupId.Value, out var membership))
            return;

        netComp.Groups[msg.GroupId.Value] = membership with { MapTrackingEnabled = !membership.MapTrackingEnabled };
        Dirty(cardUid, netComp);
        RefreshGroupUi(msg.GroupId.Value);
    }

    private void HandleGroupSendMessage(uint ownNumber, EntityUid cardUid, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null || string.IsNullOrWhiteSpace(msg.Content) ||
            !_network.IsGroupMember(msg.GroupId.Value, ownNumber) ||
            !_network.TryCooldown(cardUid, PipBoyCooldown.Message))
            return;

        // Radio relay: log whether telecomm is available (informational, does not block messaging)
        // In the wasteland, PipBoy-to-PipBoy group chat works peer-to-peer without infrastructure.

        var content = msg.Content.Trim();
        if (content.Length > PipBoyGroupMessage.MaxContentLength)
            content = content[..PipBoyGroupMessage.MaxContentLength];

        var info = _network.GetCardDisplayInfo(cardUid);
        var groupMsg = new PipBoyGroupMessage(_timing.CurTime, content, ownNumber, info.Name);
        _network.AddGroupMessage(msg.GroupId.Value, groupMsg, msg.Actor);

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
                        Loc.GetString("pipboy-notif-group-message-title", ("group", FormattedMessage.EscapeText(group.GroupName))),
                        Loc.GetString("pipboy-notif-group-message-body", ("sender", info.Name), ("message", Truncate(content, NotificationMaxLength))));
                }
            }
        }

        // Trigger UI update for all group members who have the hub open
        RefreshGroupUi(msg.GroupId.Value);
    }

    private void HandleGroupSelect(Entity<PipBoyHubCartridgeComponent> ent, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        ent.Comp.SelectedGroupId = msg.GroupId is { } id && _network.IsGroupMember(id, ownNumber) ? id : null;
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
        _network.SetPassword((cardUid, netComp), PipBoyNetworkSystem.NormalizePassword(msg.Content));
    }

    private void HandlePasswordUnlock(EntityUid cardUid, PipBoyNetworkComponent netComp, PipBoyHubUiMessageEvent msg)
    {
        if (PipBoyNetworkSystem.NormalizePassword(msg.Content) is not { } attempt)
            return;

        _network.TryUnlock((cardUid, netComp), attempt);
    }

    private void HandleGroupAddWaypoint(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null || string.IsNullOrWhiteSpace(msg.Content) ||
            !_network.IsGroupMember(msg.GroupId.Value, ownNumber))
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
        RefreshGroupUi(msg.GroupId.Value);
    }

    private void HandleGroupRemoveWaypoint(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null || string.IsNullOrEmpty(msg.Content) ||
            !_network.IsGroupMember(msg.GroupId.Value, ownNumber))
            return;

        if (int.TryParse(msg.Content, out var index) && _network.RemoveGroupWaypoint(msg.GroupId.Value, index))
            RefreshGroupUi(msg.GroupId.Value);
    }

    private void HandleGroupSetPassword(uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (msg.GroupId == null)
            return;

        if (_network.SetGroupPassword(msg.GroupId.Value, ownNumber, PipBoyNetworkSystem.NormalizePassword(msg.Content)))
            RefreshGroupUi(msg.GroupId.Value);
    }

    private void HandleSosBeacon(EntityUid cardUid, uint ownNumber)
    {
        // #Cythisiax Edited - was NanoChatCard.PdaUid
        if (!_network.TryGetPipBoy(cardUid, out var pda) || !_network.TryCooldown(cardUid, PipBoyCooldown.Sos))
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
                    RefreshCardUi(contactNum);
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
        _network.CreateDeadDrop(ownNumber, info.Name, content, Transform(pda).MapID, pos.X, pos.Y, msg.TargetNumber);
    }

    private void HandleDeadDropCollect(EntityUid cardUid, uint ownNumber, PipBoyHubUiMessageEvent msg)
    {
        if (string.IsNullOrEmpty(msg.Content) || !_network.TryGetPipBoy(cardUid, out var pda))
            return;

        var pos = _transform.GetWorldPosition(pda);
        if (uint.TryParse(msg.Content, out var dropId))
            _network.CollectDeadDrop(dropId, ownNumber, Transform(pda).MapID, pos.X, pos.Y);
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

        // #Misfits Fix - Resolve the card directly from the loader's PDA so the lock/password
        // state is correct even before the periodic card-sync tick has run. Only the card in
        // the slot counts, so a removed card's messages are never shown.
        var cardEntity = TryComp<PdaComponent>(loader, out var pda) ? pda.ContainedId : null;
        SetCard(ent, cardEntity, (loader, loaderComp));

        var data = new PipBoyPrivateDataEvent { Loader = GetNetEntity(loader) };

        if (cardEntity is { } resolvedCard &&
            TryComp<PipBoyNetworkComponent>(resolvedCard, out var net))
        {
            // #Cythisiax Edited - the number lives on PipBoyNetworkComponent now (was NanoChatCardComponent.Number)
            ownNumber = _network.EnsureNumber(resolvedCard, net);
            hasPassword = net.Password != null;
            isLocked = net.IsLocked;
            isVisible = net.IsVisible;
            presenceStatus = net.PresenceStatus;
            data.OwnNumber = ownNumber;

            // A locked Pip-Boy sends nothing about its owner's contacts or messages.
            if (!isLocked)
            {
                contacts = net.Contacts;
                statusMessage = net.StatusMessage;
                sosAlerts = net.SosAlerts;
                contactLocs = _network.GetContactLocations((resolvedCard, net));
                groups = _network.GetGroupsForMember(ownNumber, net.Groups);
                directory = _network.GetDirectory(ownNumber);
                hasRadioConnection = _network.HasTelecommAccess(loader);

                if (ent.Comp.CurrentChat is { } open && _ui.IsUiOpen(loader, loaderComp.UiKey))
                    _network.MarkChatRead(net, open);

                data.Messages = new List<PipBoyDirectMessage>(net.Messages);
                data.Chats = _network.GetChats(net);
                data.CurrentChat = ent.Comp.CurrentChat;
                data.Muted = net.MessagesMuted;
                data.SendFailed = ent.Comp.SendFailed;
                if (ent.Comp.CurrentChat is { } chat)
                    data.NewHolderName = _network.GetNewHolderName(net, chat);

                if (ent.Comp.SelectedGroupId is { } selected && !_network.IsGroupMember(selected, ownNumber))
                    ent.Comp.SelectedGroupId = null;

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
                    nearbyDeadDrops = _network.GetNearbyDeadDrops(Transform(loader).MapID, pos.X, pos.Y, ownNumber);

                    // #Misfits Add - Notify player about newly detected dead drops
                    foreach (var drop in nearbyDeadDrops)
                    {
                        if (ent.Comp.NotifiedDeadDropIds.Add(drop.Id))
                        {
                            NotifyCardHolder(resolvedCard,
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
            hasRadioConnection);

        _cartridge.UpdateCartridgeUiState(loader, state);

        foreach (var actor in _ui.GetActors(loader, loaderComp.UiKey))
        {
            RaiseNetworkEvent(data, actor);
        }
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

    // Trimmed and cut to length, or null if there is nothing left.
    private static string? Cut(string? text, int maxLength)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;

        return text.Length <= maxLength ? text : text[..maxLength];
    }

    // #Misfits Add - Truncate a string for notification display.
    private static string Truncate(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..maxLength] + " [...]";
    }

    #endregion
}
