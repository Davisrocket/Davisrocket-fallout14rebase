// #Cythisiax Added - fork port: the client side of admin ahelp tickets. Keeps the ticket cache the ahelp window, admin
// menu and audit window read, sends claim/resolve requests and shows a toast for a new ticket.
using System.Linq;
using Content.Client._ft14.Administration.UI;
using Content.Shared._ft14.Administration;
using Content.Shared.GameTicking;
using Robust.Shared.Network;

namespace Content.Client.Administration.Systems;

public sealed partial class BwoinkSystem
{
    private const float ToastSeconds = 6f;

    private readonly Dictionary<NetUserId, HelpTicketInfo> _tickets = new();
    private readonly HashSet<int> _knownTickets = new();
    private TicketToastPopup? _toast;
    private float _toastTimeLeft;

    /// <summary>A ticket was opened or changed.</summary>
    public event Action<HelpTicketInfo>? OnTicketUpdated;

    /// <summary>The whole ticket list was replaced.</summary>
    public event Action? OnTicketListReceived;

    public event Action<HelpTicketAuditResponseMessage>? OnAuditLogReceived;

    /// <summary>This round's tickets by player.</summary>
    public IReadOnlyDictionary<NetUserId, HelpTicketInfo> CachedTickets => _tickets;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<HelpTicketUpdatedMessage>(OnTicketUpdatedMessage);
        SubscribeNetworkEvent<HelpTicketListMessage>(OnTicketListMessage);
        SubscribeNetworkEvent<HelpTicketAuditResponseMessage>(msg => OnAuditLogReceived?.Invoke(msg));
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(_ => ClearTickets());
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        // the toast is removed from here, removing it during the UI's own frame update crashed the fork's client
        if (_toast == null)
            return;

        _toastTimeLeft -= frameTime;
        if (_toastTimeLeft <= 0f)
            RemoveToast();
    }

    private void OnTicketUpdatedMessage(HelpTicketUpdatedMessage msg)
    {
        var ticket = msg.Ticket;
        if (ticket.Type != HelpTicketType.AdminHelp)
            return;

        _tickets[ticket.PlayerId] = ticket;

        if (_knownTickets.Add(ticket.TicketId) && ticket.Status == HelpTicketStatus.Open)
            ShowNewTicketToast(ticket);

        OnTicketUpdated?.Invoke(ticket);
    }

    private void OnTicketListMessage(HelpTicketListMessage msg)
    {
        if (msg.ListType != HelpTicketType.AdminHelp)
            return;

        _tickets.Clear();
        _knownTickets.Clear();
        foreach (var ticket in msg.Tickets.Where(t => t.Type == HelpTicketType.AdminHelp))
        {
            _tickets[ticket.PlayerId] = ticket;
            _knownTickets.Add(ticket.TicketId);
        }

        OnTicketListReceived?.Invoke();
    }

    private void ClearTickets()
    {
        _tickets.Clear();
        _knownTickets.Clear();
        RemoveToast();
        OnTicketListReceived?.Invoke();
    }

    private void ShowNewTicketToast(HelpTicketInfo ticket)
    {
        RemoveToast();
        _toast = new TicketToastPopup();
        _toast.Show(Loc.GetString("ticket-system-toast-new-title"),
            Loc.GetString("ticket-system-toast-new-body", ("id", ticket.TicketId), ("player", ticket.PlayerName)));
        _toastTimeLeft = ToastSeconds;
    }

    private void RemoveToast()
    {
        _toast?.Orphan();
        _toast = null;
    }

    public void ClaimTicket(int ticketId)
    {
        RaiseNetworkEvent(new HelpTicketClaimMessage(ticketId, HelpTicketType.AdminHelp));
    }

    public void ResolveTicket(int ticketId)
    {
        RaiseNetworkEvent(new HelpTicketResolveMessage(ticketId, HelpTicketType.AdminHelp));
    }

    public void UnclaimTicket(int ticketId)
    {
        RaiseNetworkEvent(new HelpTicketUnclaimMessage(ticketId, HelpTicketType.AdminHelp));
    }

    public void ReopenTicket(int ticketId)
    {
        RaiseNetworkEvent(new HelpTicketReopenMessage(ticketId, HelpTicketType.AdminHelp));
    }

    public void RequestTicketList()
    {
        RaiseNetworkEvent(new HelpTicketRequestListMessage(HelpTicketType.AdminHelp));
    }

    public void RequestAuditLog(HelpTicketAuditRequestMessage request)
    {
        RaiseNetworkEvent(request);
    }
}
