// #Cythisiax Added - fork port: ahelp tickets in Wizden's admin ahelp window. Adds the status filter above the player
// list, the ticket number and state on each player, and the bar above the chat with claim, unclaim, resolve and reopen.
using System.Linq;
using Content.Client.Administration.Systems;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Client.Administration.UI.Bwoink;

public sealed partial class BwoinkControl
{
    private BwoinkSystem? _ticketSystem;

    // null shows everyone, the same as without tickets
    private HelpTicketStatus? _ticketFilter;

    private readonly List<(HelpTicketStatus? Status, Button Button)> _ticketFilterButtons = new();
    private BoxContainer _ticketBar = default!;
    private RichTextLabel _ticketLabel = default!;
    private Button _claimButton = default!;
    private Button _unclaimButton = default!;
    private Button _resolveButton = default!;
    private Button _reopenButton = default!;

    private void InitializeTickets()
    {
        var system = IoCManager.Resolve<IEntityManager>().System<BwoinkSystem>();
        _ticketSystem = system;

        var filters = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        AddTicketFilter(filters, null);
        AddTicketFilter(filters, HelpTicketStatus.Open);
        AddTicketFilter(filters, HelpTicketStatus.Claimed);
        AddTicketFilter(filters, HelpTicketStatus.Resolved);
        ChannelSelector.AddChild(filters);
        filters.SetPositionFirst();
        ChannelSelector.TicketFilter = info => _ticketFilter == null || GetTicket(info.SessionId)?.Status == _ticketFilter;

        _ticketBar = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 4,
            Margin = new Thickness(4, 2),
            Visible = false,
        };
        _ticketLabel = new RichTextLabel { HorizontalExpand = true, VerticalAlignment = VAlignment.Center };
        _ticketBar.AddChild(_ticketLabel);
        _claimButton = AddTicketButton("ticket-system-claim-button", id => system.ClaimTicket(id));
        _unclaimButton = AddTicketButton("ticket-system-unclaim-button", id => system.UnclaimTicket(id));
        _resolveButton = AddTicketButton("ticket-system-resolve-button", id => system.ResolveTicket(id));
        _reopenButton = AddTicketButton("ticket-system-reopen-button", id => system.ReopenTicket(id));
        var chatColumn = BwoinkArea.Parent!;
        chatColumn.AddChild(_ticketBar);
        _ticketBar.SetPositionFirst();

        var wizdenText = ChannelSelector.OverrideText;
        ChannelSelector.OverrideText = (info, text) =>
            GetTicketTag(info.SessionId) + (wizdenText?.Invoke(info, text) ?? text);

        var wizdenOrder = ChannelSelector.Comparison;
        ChannelSelector.Comparison = (a, b) =>
        {
            // pinned stay on top, then unclaimed tickets, then Wizden's order
            if (a.IsPinned != b.IsPinned)
                return a.IsPinned ? -1 : 1;

            var aOpen = GetTicket(a.SessionId)?.Status == HelpTicketStatus.Open;
            var bOpen = GetTicket(b.SessionId)?.Status == HelpTicketStatus.Open;
            if (aOpen != bOpen)
                return aOpen ? -1 : 1;

            return wizdenOrder?.Invoke(a, b) ?? 0;
        };

        ChannelSelector.OnSelectionChanged += _ => UpdateTicketBar();
        UpdateTicketFilterButtons();
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();

        if (_ticketSystem == null)
            return;

        _ticketSystem.OnTicketUpdated += OnTicketUpdated;
        _ticketSystem.OnTicketListReceived += RefreshTickets;
        RefreshTickets();
        _ticketSystem.RequestTicketList();
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        if (_ticketSystem == null)
            return;

        _ticketSystem.OnTicketUpdated -= OnTicketUpdated;
        _ticketSystem.OnTicketListReceived -= RefreshTickets;
    }

    private HelpTicketInfo? GetTicket(NetUserId player)
    {
        return _ticketSystem?.CachedTickets.GetValueOrDefault(player);
    }

    private string GetTicketTag(NetUserId player)
    {
        if (GetTicket(player) is not { } ticket)
            return string.Empty;

        var tag = ticket.Status switch
        {
            HelpTicketStatus.Open => Loc.GetString("ticket-system-tag-open", ("id", ticket.TicketId)),
            HelpTicketStatus.Claimed => Loc.GetString("ticket-system-tag-claimed",
                ("id", ticket.TicketId),
                ("admin", ticket.ClaimedByName ?? "?")),
            _ => Loc.GetString("ticket-system-tag-resolved", ("id", ticket.TicketId)),
        };
        return tag + " ";
    }

    private void OnTicketUpdated(HelpTicketInfo ticket)
    {
        // follow the open chat into its new state instead of letting the filter drop it
        if (_ticketFilter != null && _currentPlayer?.SessionId == ticket.PlayerId)
            _ticketFilter = ticket.Status;

        RefreshTickets();
    }

    private void RefreshTickets()
    {
        UpdateTicketFilterButtons();
        PopulateList();
        UpdateTicketBar();
    }

    // called before the window jumps to a channel, so the filter does not hide it
    private void ShowTicketChannel(NetUserId channel)
    {
        if (_ticketFilter == null || GetTicket(channel)?.Status == _ticketFilter)
            return;

        _ticketFilter = null;
        UpdateTicketFilterButtons();
    }

    private void AddTicketFilter(BoxContainer row, HelpTicketStatus? status)
    {
        var button = new Button { ToggleMode = true, HorizontalExpand = true, ClipText = true };
        button.OnPressed += _ =>
        {
            _ticketFilter = status;
            UpdateTicketFilterButtons();
            PopulateList();
        };
        row.AddChild(button);
        _ticketFilterButtons.Add((status, button));
    }

    private void UpdateTicketFilterButtons()
    {
        foreach (var (status, button) in _ticketFilterButtons)
        {
            var count = _ticketSystem?.CachedTickets.Values.Count(t => t.Status == status) ?? 0;
            button.Text = status switch
            {
                HelpTicketStatus.Open => Loc.GetString("ticket-system-filter-open", ("count", count)),
                HelpTicketStatus.Claimed => Loc.GetString("ticket-system-filter-claimed", ("count", count)),
                HelpTicketStatus.Resolved => Loc.GetString("ticket-system-filter-resolved", ("count", count)),
                _ => Loc.GetString("ticket-system-filter-all"),
            };
            button.Pressed = status == _ticketFilter;
        }
    }

    private Button AddTicketButton(string text, Action<int> action)
    {
        var button = new Button { Text = Loc.GetString(text) };
        button.OnPressed += _ =>
        {
            if (_currentPlayer != null && GetTicket(_currentPlayer.SessionId) is { } ticket)
                action(ticket.TicketId);
        };
        _ticketBar.AddChild(button);
        return button;
    }

    private void UpdateTicketBar()
    {
        if (_currentPlayer == null || GetTicket(_currentPlayer.SessionId) is not { } ticket)
        {
            _ticketBar.Visible = false;
            return;
        }

        var (color, status) = ticket.Status switch
        {
            HelpTicketStatus.Open => (Color.Red, Loc.GetString("ticket-system-status-open")),
            HelpTicketStatus.Claimed => (Color.Yellow,
                Loc.GetString("ticket-system-status-claimed", ("admin", ticket.ClaimedByName ?? "?"))),
            _ => (Color.LimeGreen,
                Loc.GetString("ticket-system-status-resolved", ("admin", ticket.ResolvedByName ?? "?"))),
        };

        var message = new FormattedMessage();
        message.AddText(Loc.GetString("ticket-system-bar-title", ("id", ticket.TicketId)) + " ");
        message.PushColor(color);
        message.AddText(status);
        message.Pop();
        _ticketLabel.SetMessage(message);

        _claimButton.Visible = ticket.Status == HelpTicketStatus.Open;
        _unclaimButton.Visible = ticket.Status == HelpTicketStatus.Claimed;
        _resolveButton.Visible = ticket.Status != HelpTicketStatus.Resolved;
        _reopenButton.Visible = ticket.Status == HelpTicketStatus.Resolved;
        _ticketBar.Visible = true;
    }
}
