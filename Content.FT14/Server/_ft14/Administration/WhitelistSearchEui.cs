// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/WhitelistSearchEui.cs
// Server-side EUI for the Whitelist Search admin panel, on top of Wizden's JobWhitelistManager.
using System.Linq;
using System.Threading.Tasks;
using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Server.EUI;
using Content.Server.Players.JobWhitelist;
using Content.Server._ft14.Administration.WhitelistLogs;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.Eui;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Administration;

public sealed partial class WhitelistSearchEui : BaseEui
{
    /// <summary>Most search hits sent to the client, so a one-letter match on a big server stays small.</summary>
    private const int MaxSearchResults = 25;

    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private JobWhitelistManager _jobWhitelist = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IPlayerManager _players = default!;

    private readonly ISawmill _sawmill;

    private List<WhitelistPlayerInfo> _searchResults = new();
    private NetUserId? _selectedPlayerId;
    private string? _selectedPlayerName;
    private HashSet<ProtoId<JobPrototype>>? _whitelists;

    public WhitelistSearchEui()
    {
        IoCManager.InjectDependencies(this);
        _sawmill = _log.GetSawmill("admin.whitelist_search_eui");
    }

    public override EuiStateBase GetNewState()
    {
        return new WhitelistSearchEuiState(
            _searchResults,
            _selectedPlayerName,
            _selectedPlayerId,
            _whitelists);
    }

    public override async void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        try
        {
            // Gate on Admin flag so all admins can manage whitelists.
            if (!_admin.HasAdminFlag(Player, AdminFlags.Admin))
            {
                _sawmill.Warning($"{Player.Name} ({Player.UserId}) tried to use whitelist search without permission");
                return;
            }

            switch (msg)
            {
                case SearchPlayersMessage search:
                    await HandleSearch(search.Query);
                    break;
                case SelectPlayerMessage select:
                    await HandleSelectPlayer(select.PlayerId);
                    break;
                case SetWhitelistSearchJobMessage setJob:
                    HandleSetJobs(setJob.Jobs, setJob.Whitelisting);
                    break;
            }
        }
        catch (Exception e)
        {
            _sawmill.Error($"Error handling EUI message: {e}");
        }
    }

    // #Cythisiax Edited - the fork searched the player table by partial name with a fork-only DB method.
    // Wizden only has exact lookups, so this matches connected players by partial name and adds the exact-name
    // database lookup (which also finds offline players) for the full ckey.
    private async Task HandleSearch(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            _searchResults = new List<WhitelistPlayerInfo>();
            StateDirty();
            return;
        }

        try
        {
            var found = new Dictionary<NetUserId, string>();

            foreach (var session in _players.Sessions)
            {
                if (session.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    found[session.UserId] = session.Name;

                if (found.Count >= MaxSearchResults)
                    break;
            }

            var exact = await _db.GetPlayerRecordByUserName(query);
            if (exact != null)
                found[exact.UserId] = exact.LastSeenUserName;

            _searchResults = found
                .Select(pair => new WhitelistPlayerInfo(pair.Key, pair.Value))
                .OrderBy(info => info.UserName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception e)
        {
            _sawmill.Error($"Error searching players by name '{query}': {e}");
            _searchResults = new List<WhitelistPlayerInfo>();
        }

        StateDirty();
    }

    private async Task HandleSelectPlayer(NetUserId playerId)
    {
        var record = await _db.GetPlayerRecordByUserId(playerId);
        if (record == null)
        {
            _sawmill.Warning($"Admin {Player.Name} tried to select non-existent player {playerId}");
            return;
        }

        _selectedPlayerId = playerId;
        _selectedPlayerName = record.LastSeenUserName;

        _whitelists = new HashSet<ProtoId<JobPrototype>>();
        var jobs = await _db.GetJobWhitelists(playerId.UserId);
        foreach (var id in jobs)
        {
            if (_proto.HasIndex<JobPrototype>(id))
                _whitelists.Add(id);
        }

        StateDirty();
    }

    private void HandleSetJobs(List<ProtoId<JobPrototype>> jobs, bool whitelisting)
    {
        if (_selectedPlayerId == null || _whitelists == null)
            return;

        var validJobs = jobs
            .Where(job => _proto.HasIndex(job))
            .Distinct()
            .ToList();

        if (validJobs.Count == 0)
            return;

        if (whitelisting)
        {
            PromptWhitelistGrant(validJobs);
        }
        else
        {
            foreach (var job in validJobs)
            {
                _jobWhitelist.RemoveWhitelist(_selectedPlayerId.Value, job);
                _whitelists.Remove(job);
            }

            var removedJobs = string.Join(", ", validJobs);
            _sawmill.Info($"{Player.Name} ({Player.UserId}) removed job whitelist(s) [{removedJobs}] from player {_selectedPlayerName} ({_selectedPlayerId.Value.UserId})");
            _entManager.System<WhitelistLogSystem>().AddEntry(
                "Removed",
                Player.Name,
                _selectedPlayerName ?? _selectedPlayerId.Value.ToString(),
                removedJobs);
        }

        StateDirty();
    }

    private void PromptWhitelistGrant(List<ProtoId<JobPrototype>> jobs)
    {
        _entManager.System<QuickDialogSystem>().OpenDialog<string, string, string>(
            Player,
            "Job Whitelist Justification",
            "Reason:",
            "Discord Username:",
            "Application - YES | NO",
            (reason, discordUsername, applicationResponse) =>
            {
                reason = reason.Trim();
                discordUsername = discordUsername.Trim();
                applicationResponse = applicationResponse.Trim();

                var wasApplication = ParseYesNo(applicationResponse);

                if (string.IsNullOrWhiteSpace(reason) ||
                    string.IsNullOrWhiteSpace(discordUsername) ||
                    wasApplication == null)
                {
                    _chat.DispatchServerMessage(Player, "Reason, Discord username, and YES or NO for application are all required.");
                    StateDirty();
                    PromptWhitelistGrant(jobs);
                    return;
                }

                ApplyWhitelistGrant(jobs, reason, discordUsername, wasApplication.Value);
            },
            () => StateDirty());
    }

    private void ApplyWhitelistGrant(List<ProtoId<JobPrototype>> jobs, string reason, string discordUsername, bool wasApplication)
    {
        if (_selectedPlayerId == null || _whitelists == null || _selectedPlayerName == null)
            return;

        var addedJobs = new List<ProtoId<JobPrototype>>();
        foreach (var job in jobs)
        {
            if (_whitelists.Contains(job))
                continue;

            _jobWhitelist.AddWhitelist(_selectedPlayerId.Value, job);
            _whitelists.Add(job);
            addedJobs.Add(job);
        }

        if (addedJobs.Count == 0)
        {
            StateDirty();
            return;
        }

        var jobList = string.Join(", ", addedJobs);
        var applicationText = wasApplication ? "Yes" : "No";

        _sawmill.Info(
            $"{Player.Name} ({Player.UserId}) added job whitelist(s) [{jobList}] to player {_selectedPlayerName} ({_selectedPlayerId.Value.UserId}) | reason={reason} | was_application={applicationText} | discord={discordUsername}");

        // #Cythisiax Edited - LogType.AdminAudit is fork-only, Wizden's AdminCommands is the closest log type
        _adminLog.Add(
            LogType.AdminCommands,
            LogImpact.Medium,
            $"{Player:actor} granted job whitelist(s) [{jobList}] to {_selectedPlayerName:subject}. Reason: {reason}. Was application: {applicationText}. Discord: {discordUsername}");

        var adminNotice =
            $"Admin {Player.Name} has given {_selectedPlayerName} job whitelist(s) for {jobList}. Reason: {reason}. Was application: {applicationText}. Discord: {discordUsername}.";

        _chat.SendAdminAnnouncement(adminNotice);
        // #Cythisiax Removed - MoMMI relay of the notice, MoMMI is dropped in the Wizden port
        _entManager.System<WhitelistLogSystem>().AddEntry(
            "Granted",
            Player.Name,
            _selectedPlayerName,
            jobList,
            reason,
            discordUsername,
            applicationText);

        StateDirty();
    }

    private static bool? ParseYesNo(string input)
    {
        return input.ToUpperInvariant() switch
        {
            "YES" or "Y" => true,
            "NO" or "N" => false,
            _ => null,
        };
    }
}
