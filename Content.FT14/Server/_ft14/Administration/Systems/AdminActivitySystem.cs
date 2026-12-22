// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/Systems/MisfitsAdminActivitySystem.cs
// Server handler for the Staff Panel "Activity Log" button.
// Receives a net message from the client and opens AdminLogsEui with its type filter preset
// to significant admin-action log types (Verb, AdminMessage, etc.).
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Content.Shared.Database;

namespace Content.Server._ft14.Administration.Systems;

public sealed partial class AdminActivitySystem : EntitySystem
{
    [Dependency] private IAdminManager _adminMgr = default!;
    [Dependency] private EuiManager _euiMgr = default!;

    /// <summary>
    /// Log types that represent significant admin-initiated actions (verbs, spawns, deletes, etc.)
    /// </summary>
    private static readonly HashSet<LogType> AdminActionTypes = new()
    {
        LogType.Verb,           // Godmode, rejuv, freeze, erase, etc.
        LogType.AdminMessage,   // Subtle messages, prayers
        LogType.EntitySpawn,    // Admin-spawned entities
        LogType.EntityDelete,   // Admin-deleted entities
        LogType.Teleport,       // Teleports
        LogType.Mind,           // Ghost, repossess, suicide, objectives
        LogType.EventAnnounced, // Event announcements
        LogType.EventStarted,   // Events started
        LogType.EventRan,       // Events run manually
        LogType.EventStopped,   // Events stopped
    };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<OpenAdminActivityLogMsg>(OnOpenActivityLog);
    }

    private void OnOpenActivityLog(OpenAdminActivityLogMsg msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;

        // Only admins with log access may open the activity log.
        if (!_adminMgr.HasAdminFlag(session, AdminFlags.Logs))
            return;

        // #Cythisiax Edited - the fork pre-seeded the server filter plus an impact filter.
        // Wizden's log window asks the server for logs itself, so the window's type selection is preset instead
        // (same way AdminLogManager.OpenEui presets a search). The High/Extreme impact filter is not carried over.
        var eui = new AdminLogsEui();
        _euiMgr.OpenEui(eui, session);
        eui.SetLogFilter(types: AdminActionTypes);
    }
}
