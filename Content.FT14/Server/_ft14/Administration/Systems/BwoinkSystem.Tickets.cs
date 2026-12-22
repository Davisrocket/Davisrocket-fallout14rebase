// #Cythisiax Added - fork port: admin ahelp tickets, from the fork's Content.Server/Administration/Systems/BwoinkSystem.cs.
// A ticket wraps a player's ahelp conversation: open, claimed or resolved. Tickets live in memory for the round and
// their numbers start at 1 again each round. Every change is written to help_ticket_event. Wizden's BwoinkSystem
// calls in here through short hooks. Mentor help is not ported.
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Content.Shared.Database;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server.Administration.Systems;

public sealed partial class BwoinkSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chatManager = default!;

    // cap per channel, the whole history is sent at once to an admin who joins
    private const int MaxHistoryPerChannel = 100;
    private const float TicketReminderInterval = 60f;
    private static readonly TimeSpan TicketCooldown = TimeSpan.FromMinutes(1);

    private int _nextTicketId = 1;
    private readonly Dictionary<NetUserId, HelpTicketInfo> _tickets = new();
    private readonly Dictionary<NetUserId, DateTime> _ticketCooldowns = new();
    private readonly Dictionary<NetUserId, List<BwoinkTextMessage>> _messageHistory = new();
    // admins who already got the history this connection
    private readonly HashSet<NetUserId> _replayedSessions = new();
    private float _ticketReminderTimer;

    private void InitializeTickets()
    {
        SubscribeNetworkEvent<HelpTicketClaimMessage>(OnTicketClaim);
        SubscribeNetworkEvent<HelpTicketResolveMessage>(OnTicketResolve);
        SubscribeNetworkEvent<HelpTicketUnclaimMessage>(OnTicketUnclaim);
        SubscribeNetworkEvent<HelpTicketReopenMessage>(OnTicketReopen);
        SubscribeNetworkEvent<HelpTicketRequestListMessage>(OnTicketRequestList);
        SubscribeNetworkEvent<HelpTicketAuditRequestMessage>(OnTicketAuditRequest);
        _adminManager.OnPermsChanged += OnTicketAdminPermsChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _adminManager.OnPermsChanged -= OnTicketAdminPermsChanged;
    }

    private void ResetTickets()
    {
        _tickets.Clear();
        _nextTicketId = 1;
        _messageHistory.Clear();
        _ticketCooldowns.Clear();
    }

    private void UpdateTickets(float frameTime)
    {
        _ticketReminderTimer += frameTime;
        if (_ticketReminderTimer < TicketReminderInterval)
            return;

        _ticketReminderTimer = 0f;
        var openCount = _tickets.Values.Count(t => t.Status == HelpTicketStatus.Open);
        if (openCount > 0)
            _chatManager.SendAdminAnnouncement(Loc.GetString("ticket-system-reminder-ahelp", ("count", openCount)));
    }

    private bool IsTicketStaff(ICommonSession session)
    {
        return _adminManager.GetAdminData(session)?.HasFlag(AdminFlags.Adminhelp) ?? false;
    }

    /// <summary>
    ///     A player's message opens a ticket, an admin's reply claims it. Returns false if the message must be dropped.
    /// </summary>
    private bool HandleTicketMessage(NetUserId channel, ICommonSession sender, bool senderIsStaff, bool adminOnly)
    {
        if (!senderIsStaff)
            return TryOpenTicket(channel, sender.Name);

        // a note between admins is not a reply to the player
        if (adminOnly)
            return true;

        if (!_tickets.ContainsKey(channel))
        {
            var targetName = _playerManager.TryGetSessionById(channel, out var target)
                ? target.Name
                : channel.ToString();
            EnsureTicket(channel, targetName);
        }

        if (_tickets.TryGetValue(channel, out var ticket) && ticket.Status == HelpTicketStatus.Open)
        {
            ticket.Status = HelpTicketStatus.Claimed;
            ticket.ClaimedByName = sender.Name;
            ticket.ClaimedById = sender.UserId;
            BroadcastTicketUpdate(ticket);
        }

        return true;
    }

    /// <summary>
    ///     Opens a ticket for a message that is not from an admin in game. That includes Discord replies, as on the
    ///     fork. Returns false during the cooldown after a resolve.
    /// </summary>
    private bool TryOpenTicket(NetUserId channel, string senderName)
    {
        if (_ticketCooldowns.TryGetValue(channel, out var cooldownEnd) && DateTime.Now < cooldownEnd)
        {
            SendTicketPlayerNotice(channel, Loc.GetString("ticket-system-cooldown-blocked"));
            return false;
        }

        EnsureTicket(channel, senderName);
        return true;
    }

    // opens a ticket if the player has none, or a new one if their last one is resolved
    private void EnsureTicket(NetUserId playerId, string playerName)
    {
        var existing = _tickets.GetValueOrDefault(playerId);
        if (existing != null && existing.Status != HelpTicketStatus.Resolved)
            return;

        var ticket = new HelpTicketInfo
        {
            TicketId = _nextTicketId++,
            PlayerId = playerId,
            PlayerName = playerName,
            Status = HelpTicketStatus.Open,
            Type = HelpTicketType.AdminHelp,
            CreatedAt = DateTime.Now,
        };
        _tickets[playerId] = ticket;
        BroadcastTicketUpdate(ticket);
        SendTicketSystemMessage(playerId,
            Loc.GetString("ticket-system-created", ("id", ticket.TicketId), ("player", playerName), ("type", "AHELP")));
        LogTicketEvent(ticket,
            existing == null ? "created" : "created (from previously resolved conversation)",
            playerName,
            LogImpact.Low);
        PersistTicketEvent(ticket, HelpTicketEventType.Created);
    }

    private void BroadcastTicketUpdate(HelpTicketInfo ticket)
    {
        var msg = new HelpTicketUpdatedMessage(ticket);
        foreach (var admin in GetTargetAdmins())
        {
            RaiseNetworkEvent(msg, admin);
        }
    }

    private void AddTicketHistory(BwoinkTextMessage message)
    {
        var history = _messageHistory.GetOrNew(message.UserId);
        // no sound on replay
        history.Add(new BwoinkTextMessage(message.UserId,
            message.TrueSender,
            message.Text,
            message.SentAt,
            playSound: false,
            adminOnly: message.AdminOnly));

        if (history.Count > MaxHistoryPerChannel)
            history.RemoveRange(0, history.Count - MaxHistoryPerChannel);
    }

    private void RecordTicketMessage(BwoinkTextMessage message, string senderName, bool senderIsStaff, string rawText)
    {
        AddTicketHistory(message);

        var ticketText = _tickets.TryGetValue(message.UserId, out var ticket) ? $"#{ticket.TicketId}" : "<none>";
        var direction = senderIsStaff ? "staff->player" : "player->staff";
        _adminLog.Add(LogType.AdminMessage, LogImpact.Low,
            $"AHELP message ticket={ticketText} direction={direction} sender={senderName}: {rawText}");
    }

    // a ticket notice in the admin's chat panel, and in admin chat
    private void SendTicketSystemMessage(NetUserId playerId, string text)
    {
        var message = new BwoinkTextMessage(playerId,
            SystemUserId,
            $"[color=cyan]{FormattedMessage.EscapeText(text)}[/color]",
            playSound: false);
        AddTicketHistory(message);

        foreach (var admin in GetTargetAdmins())
        {
            RaiseNetworkEvent(message, admin);
        }

        _chatManager.SendAdminAnnouncement(text, flagWhitelist: AdminFlags.Adminhelp);
    }

    // only the player sees this one
    private void SendTicketPlayerNotice(NetUserId playerId, string text)
    {
        if (!_playerManager.TryGetSessionById(playerId, out var session))
            return;

        var message = new BwoinkTextMessage(playerId,
            SystemUserId,
            $"[color=yellow]{FormattedMessage.EscapeText(text)}[/color]",
            playSound: false);
        RaiseNetworkEvent(message, session.Channel);
    }

    private void TicketsForgetReplay(SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.Disconnected)
            _replayedSessions.Remove(e.Session.UserId);
    }

    private void AutoResolveTicket(SessionStatusEventArgs e)
    {
        if (e.NewStatus != SessionStatus.Disconnected
            || !_tickets.TryGetValue(e.Session.UserId, out var ticket)
            || ticket.Status == HelpTicketStatus.Resolved)
            return;

        ticket.Status = HelpTicketStatus.Resolved;
        ticket.ResolvedByName = "System";
        ticket.ResolvedById = null;
        ticket.ResolvedAt = DateTime.Now;
        BroadcastTicketUpdate(ticket);
        LogTicketEvent(ticket, "auto-resolved on disconnect", "System", LogImpact.Medium);
        PersistTicketEvent(ticket, HelpTicketEventType.AutoResolved);
    }

    // sends tickets and this round's messages to someone who got the Adminhelp flag: on join and on readmin
    private void OnTicketAdminPermsChanged(AdminPermsChangedEventArgs args)
    {
        if (args.Flags == null || !args.Flags.Value.HasFlag(AdminFlags.Adminhelp))
        {
            _replayedSessions.Remove(args.Player.UserId);
            return;
        }

        if (!_replayedSessions.Add(args.Player.UserId))
            return;

        if (_tickets.Count > 0)
        {
            RaiseNetworkEvent(
                new HelpTicketListMessage(_tickets.Values.ToList(), HelpTicketType.AdminHelp),
                args.Player.Channel);
        }

        foreach (var messages in _messageHistory.Values)
        {
            foreach (var message in messages)
            {
                RaiseNetworkEvent(message, args.Player.Channel);
            }
        }
    }

    // the checks every ticket request from a client has to pass
    private bool TryGetRequestedTicket(
        int ticketId,
        HelpTicketType type,
        EntitySessionEventArgs args,
        [NotNullWhen(true)] out HelpTicketInfo? ticket)
    {
        ticket = null;
        if (type != HelpTicketType.AdminHelp || !IsTicketStaff(args.SenderSession))
            return false;

        ticket = _tickets.Values.FirstOrDefault(t => t.TicketId == ticketId);
        return ticket != null;
    }

    private void OnTicketClaim(HelpTicketClaimMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetRequestedTicket(msg.TicketId, msg.Type, args, out var ticket)
            || ticket.Status == HelpTicketStatus.Resolved)
            return;

        var admin = args.SenderSession;
        ticket.Status = HelpTicketStatus.Claimed;
        ticket.ClaimedByName = admin.Name;
        ticket.ClaimedById = admin.UserId;
        BroadcastTicketUpdate(ticket);
        LogTicketEvent(ticket, "claimed", admin.Name, LogImpact.Low);
        PersistTicketEvent(ticket, HelpTicketEventType.Claimed, admin);
    }

    private void OnTicketResolve(HelpTicketResolveMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetRequestedTicket(msg.TicketId, msg.Type, args, out var ticket)
            || ticket.Status == HelpTicketStatus.Resolved)
            return;

        var admin = args.SenderSession;
        ticket.Status = HelpTicketStatus.Resolved;
        ticket.ResolvedByName = admin.Name;
        ticket.ResolvedById = admin.UserId;
        ticket.ResolvedAt = DateTime.Now;
        BroadcastTicketUpdate(ticket);

        _ticketCooldowns[ticket.PlayerId] = DateTime.Now + TicketCooldown;
        SendTicketPlayerNotice(ticket.PlayerId, Loc.GetString("ticket-system-resolved-with-cooldown"));

        var age = (DateTime.Now - ticket.CreatedAt).TotalMinutes;
        LogTicketEvent(ticket, $"resolved ({age:F1}m since created)", admin.Name, LogImpact.Medium);
        PersistTicketEvent(ticket, HelpTicketEventType.Resolved, admin);
    }

    private void OnTicketUnclaim(HelpTicketUnclaimMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetRequestedTicket(msg.TicketId, msg.Type, args, out var ticket)
            || ticket.Status != HelpTicketStatus.Claimed)
            return;

        var admin = args.SenderSession;
        ticket.Status = HelpTicketStatus.Open;
        ticket.ClaimedByName = null;
        ticket.ClaimedById = null;
        BroadcastTicketUpdate(ticket);
        LogTicketEvent(ticket, "unclaimed", admin.Name, LogImpact.Low);
        PersistTicketEvent(ticket, HelpTicketEventType.Unclaimed, admin);
    }

    private void OnTicketReopen(HelpTicketReopenMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetRequestedTicket(msg.TicketId, msg.Type, args, out var ticket)
            || ticket.Status != HelpTicketStatus.Resolved)
            return;

        var admin = args.SenderSession;
        ticket.Status = HelpTicketStatus.Open;
        ticket.ClaimedByName = null;
        ticket.ClaimedById = null;
        ticket.ResolvedByName = null;
        ticket.ResolvedById = null;
        ticket.ResolvedAt = null;
        BroadcastTicketUpdate(ticket);
        _ticketCooldowns.Remove(ticket.PlayerId);
        LogTicketEvent(ticket, "reopened", admin.Name, LogImpact.Medium);
        PersistTicketEvent(ticket, HelpTicketEventType.Reopened, admin);
    }

    private void OnTicketRequestList(HelpTicketRequestListMessage msg, EntitySessionEventArgs args)
    {
        if (msg.Type != HelpTicketType.AdminHelp || !IsTicketStaff(args.SenderSession))
            return;

        RaiseNetworkEvent(
            new HelpTicketListMessage(_tickets.Values.ToList(), HelpTicketType.AdminHelp),
            args.SenderSession.Channel);
    }

    private void LogTicketEvent(HelpTicketInfo ticket, string action, string actorName, LogImpact impact)
    {
        _adminLog.Add(LogType.AdminMessage, impact,
            $"AHELP ticket #{ticket.TicketId} {action} | player={ticket.PlayerName} ({ticket.PlayerId}) | actor={actorName} | status={ticket.Status}");
    }

    // fire and forget, a database problem must not break ahelp
    private void PersistTicketEvent(HelpTicketInfo ticket, HelpTicketEventType eventType, ICommonSession? admin = null)
    {
        var record = new HelpTicketEvent
        {
            PlayerId = ticket.PlayerId.UserId,
            PlayerName = ticket.PlayerName,
            TicketId = ticket.TicketId,
            TicketType = (int) ticket.Type,
            EventType = (int) eventType,
            AdminName = admin?.Name,
            AdminId = admin?.UserId.UserId,
            OccurredAt = DateTime.UtcNow,
        };

        var ticketId = ticket.TicketId;
        _dbManager.AddHelpTicketEventAsync(record).ContinueWith(task =>
            {
                if (task.IsFaulted)
                    Log.Error($"Failed to save {eventType} event for ahelp ticket #{ticketId}: {task.Exception}");
            },
            TaskScheduler.Default);
    }
}
