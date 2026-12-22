// #Cythisiax Added - fork port: the ahelp ticket audit log window's server side. Events come from help_ticket_event,
// the admin action and player log tabs from the admin logs (Logs flag only).
using System.Linq;
using Content.Server.Administration.Logs;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;

namespace Content.Server.Administration.Systems;

public sealed partial class BwoinkSystem
{
    private const int TicketAuditPageSize = 100;

    // the fork's AdminAudit log type, admin logs copied over from the old server still carry it
    private const LogType ForkAdminAuditLogType = (LogType) 201;

    private async void OnTicketAuditRequest(HelpTicketAuditRequestMessage msg, EntitySessionEventArgs args)
    {
        var admin = args.SenderSession;
        if (!IsTicketStaff(admin))
            return;

        try
        {
            var actionLogs = new List<SharedAdminLog>();
            var playerLogs = new List<SharedAdminLog>();
            var hasMoreActions = false;
            var hasMorePlayerLogs = false;
            var canViewActions = _adminManager.HasAdminFlag(admin, AdminFlags.Logs);
            var actionPlayerId = msg.FilterPlayerId;
            var actionPlayerName = msg.FilterPlayerName;
            var actionOffset = Math.Max(0, msg.AdminLogOffset);
            var playerOffset = Math.Max(0, msg.PlayerLogOffset);
            var offset = Math.Max(0, msg.Offset);

            if (canViewActions)
            {
                if (actionPlayerId == null && !string.IsNullOrWhiteSpace(actionPlayerName))
                {
                    var exactPlayer = await _playerLocator.LookupIdByNameAsync(actionPlayerName);
                    if (exactPlayer != null)
                    {
                        actionPlayerId = exactPlayer.UserId.UserId;
                        actionPlayerName = null;
                    }
                }

                actionLogs = await _adminLog.All(new LogFilter
                {
                    Types = new HashSet<LogType> { LogType.AdminCommands, ForkAdminAuditLogType },
                    After = msg.FilterStartDate?.ToUniversalTime().AddTicks(-1),
                    Before = msg.FilterEndDate?.ToUniversalTime().AddTicks(1),
                    AnyPlayers = actionPlayerId is { } playerId ? new[] { playerId } : null,
                    PlayerName = actionPlayerName,
                    AdminName = msg.FilterAdminName,
                    Offset = actionOffset,
                    Limit = TicketAuditPageSize + 1,
                });
                hasMoreActions = actionLogs.Count > TicketAuditPageSize;
                if (hasMoreActions)
                    actionLogs.RemoveAt(TicketAuditPageSize);

                if (actionPlayerId is { } selectedPlayer)
                {
                    playerLogs = await _adminLog.All(new LogFilter
                    {
                        AnyPlayers = new[] { selectedPlayer },
                        AdminName = msg.FilterAdminName,
                        After = msg.FilterStartDate?.ToUniversalTime().AddTicks(-1),
                        Before = msg.FilterEndDate?.ToUniversalTime().AddTicks(1),
                        Offset = playerOffset,
                        Limit = TicketAuditPageSize + 1,
                    });
                    hasMorePlayerLogs = playerLogs.Count > TicketAuditPageSize;
                    if (hasMorePlayerLogs)
                        playerLogs.RemoveAt(TicketAuditPageSize);
                }
            }

            _adminLog.Add(LogType.AdminCommands, LogImpact.Low,
                $"{admin:actor} viewed help ticket audit and admin actions (player {msg.FilterPlayerId}, admin {msg.FilterAdminName}, offset {actionOffset})");

            var (events, total) = await _dbManager.GetHelpTicketEventsAsync(
                msg.FilterPlayerId,
                Math.Clamp(msg.Limit, 1, TicketAuditPageSize),
                offset,
                msg.FilterPlayerName,
                msg.FilterAdminName,
                msg.FilterAdminId,
                msg.FilterStartDate,
                msg.FilterEndDate);

            var entries = events.Select(e => new HelpTicketAuditEntry
            {
                EventId = e.Id,
                PlayerId = e.PlayerId,
                PlayerName = e.PlayerName,
                TicketId = e.TicketId,
                TicketType = (HelpTicketType) e.TicketType,
                EventType = (HelpTicketEventType) e.EventType,
                AdminName = e.AdminName,
                AdminId = e.AdminId,
                OccurredAt = e.OccurredAt,
            }).ToList();

            List<AdminStatEntry>? adminStats = null;
            TicketPeriodSummary? periodSummary = null;
            if (msg.IncludeAdminStats)
            {
                var (stats, summary) = await _dbManager.GetAdminStatisticsAsync(msg.FilterStartDate, msg.FilterEndDate);
                adminStats = stats;
                periodSummary = summary;
            }

            RaiseNetworkEvent(
                new HelpTicketAuditResponseMessage
                {
                    Entries = entries,
                    AdminActionLogs = actionLogs,
                    AdminLogOffset = actionOffset,
                    HasMoreAdminActionLogs = hasMoreActions,
                    CanViewAdminActionLogs = canViewActions,
                    PlayerLogs = playerLogs,
                    PlayerLogOffset = playerOffset,
                    HasMorePlayerLogs = hasMorePlayerLogs,
                    HasPlayerLogFilter = actionPlayerId != null,
                    TotalCount = total,
                    Offset = offset,
                    AdminStats = adminStats,
                    PeriodSummary = periodSummary,
                },
                admin.Channel);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to load the ahelp ticket audit log: {e}");
        }
    }
}
