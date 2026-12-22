// #Cythisiax Added - lets the ahelp window's ticket filter hide players from Wizden's player list
using Content.Shared.Administration;

namespace Content.Client.Administration.UI.CustomControls;

public sealed partial class PlayerListControl
{
    public Func<PlayerInfo, bool>? TicketFilter;
}
