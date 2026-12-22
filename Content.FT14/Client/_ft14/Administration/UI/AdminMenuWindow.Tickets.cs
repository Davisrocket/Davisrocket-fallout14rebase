// #Cythisiax Added - fork port: the admin menu's Staff tab shows how many ahelp tickets are unclaimed
using System.Linq;
using Content.Client.Administration.Systems;
using Content.Shared._ft14.Administration;

namespace Content.Client.Administration.UI;

public sealed partial class AdminMenuWindow
{
    private BwoinkSystem? _ticketSystem;

    protected override void EnteredTree()
    {
        base.EnteredTree();

        _ticketSystem = IoCManager.Resolve<IEntityManager>().System<BwoinkSystem>();
        _ticketSystem.OnTicketUpdated += OnTicketUpdated;
        _ticketSystem.OnTicketListReceived += UpdateTicketBadge;
        UpdateTicketBadge();
        _ticketSystem.RequestTicketList();
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        if (_ticketSystem == null)
            return;

        _ticketSystem.OnTicketUpdated -= OnTicketUpdated;
        _ticketSystem.OnTicketListReceived -= UpdateTicketBadge;
    }

    private void OnTicketUpdated(HelpTicketInfo ticket)
    {
        UpdateTicketBadge();
    }

    private void UpdateTicketBadge()
    {
        var open = _ticketSystem?.CachedTickets.Values.Count(t => t.Status == HelpTicketStatus.Open) ?? 0;
        var title = Loc.GetString("misfits-admin-menu-staff-tab");
        if (open > 0)
            title += $" ({open})";

        MasterTabContainer.SetTabTitle((int) TabIndex.Staff, title);
    }
}
