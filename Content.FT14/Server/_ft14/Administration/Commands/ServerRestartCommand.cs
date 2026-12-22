// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/Commands/ServerRestartCommand.cs
// Admin command to perform a clean server restart via process manager (watchdog/systemd).
// NOTE: IBaseServer.Restart() is broken in the engine ("explodes very violently").
// The correct pattern is Shutdown(), the SS14 watchdog or systemd will relaunch the process.
// If the watchdog has already staged a new build (WatchdogDeploySystem.UpdatePending), the announcement reflects that.
// #Cythisiax Edited - UpdatePending now comes from WatchdogDeploySystem instead of a field added to Wizden's ServerUpdateManager
using Content.Server.Administration;
using Content.Server.Chat.Managers;
using Content.Shared.Administration;
using Robust.Server;
using Robust.Shared.Console;

namespace Content.Server._ft14.Administration.Commands;

/// <summary>
/// Performs a full server restart by shutting down cleanly so the process manager
/// (SS14 Watchdog, systemd Restart=always, etc.) can relaunch the server.
/// If the watchdog has a staged update ready, announces a deployment restart instead.
/// </summary>
[AdminCommand(AdminFlags.Server)]
public sealed partial class ServerRestartCommand : IConsoleCommand
{
    [Dependency] private IBaseServer _server = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "misfitsrestart";
    public string Description => "Performs a full server restart (clean shutdown; process manager will relaunch). Announces a deployment if a build is pending.";
    public string Help => "misfitsrestart";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        // If the watchdog already staged a new build, use the deployment announcement.
        // Otherwise use the generic restart announcement.
        var updatePending = _systems.GetEntitySystem<WatchdogDeploySystem>().UpdatePending;
        var announcement = updatePending
            ? Loc.GetString("misfits-server-restart-announcement-update")
            : Loc.GetString("misfits-server-restart-announcement");

        _chatManager.DispatchServerAnnouncement(announcement);
        _server.Shutdown(Loc.GetString("misfits-server-restart-shutdown-reason"));
    }
}
