// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/WhitelistViewEui.cs
// Server-side EUI for the Whitelist Viewer admin panel.
// #Cythisiax Edited - the fork listed players on a server-wide whitelist with a fork-only DB method.
// This lists every player that holds a Wizden job whitelist, with the jobs they hold.
using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Server.EUI;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Content.Shared.Eui;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Administration;

public sealed partial class WhitelistViewEui : BaseEui
{
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly ISawmill _sawmill;
    private List<string> _whitelistedCkeys = new();

    public WhitelistViewEui()
    {
        IoCManager.InjectDependencies(this);
        _sawmill = _log.GetSawmill("admin.whitelist_view_eui");
    }

    public override EuiStateBase GetNewState()
    {
        return new WhitelistViewEuiState(_whitelistedCkeys);
    }

    public override async void Opened()
    {
        base.Opened();
        await LoadWhitelistedPlayers();
    }

    public override async void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (!_admin.HasAdminFlag(Player, AdminFlags.Admin))
        {
            _sawmill.Warning($"{Player.Name} ({Player.UserId}) tried to use whitelist viewer without permission");
            return;
        }

        if (msg is RequestWhitelistViewMessage)
            await LoadWhitelistedPlayers();
    }

    private async Task LoadWhitelistedPlayers()
    {
        try
        {
            var roles = _proto.EnumeratePrototypes<JobPrototype>()
                .Where(job => job.Whitelisted)
                .Select(job => job.ID)
                .ToList();

            var holders = await _db.GetJobWhitelistHolders(roles);
            _whitelistedCkeys = holders
                .GroupBy(holder => holder.UserName)
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var jobs = group
                        .Select(holder => _proto.TryIndex<JobPrototype>(holder.RoleId, out var job) ? job.LocalizedName : holder.RoleId)
                        .Order(StringComparer.OrdinalIgnoreCase);
                    return $"{group.Key}: {string.Join(", ", jobs)}";
                })
                .ToList();
        }
        catch (Exception e)
        {
            _sawmill.Error($"Error loading whitelisted players: {e}");
            _whitelistedCkeys = new List<string>();
        }

        StateDirty();
    }
}
