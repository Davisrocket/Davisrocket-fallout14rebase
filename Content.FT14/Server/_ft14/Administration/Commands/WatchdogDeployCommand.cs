// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/Commands/WatchdogDeployCommand.cs
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ft14.Administration.Commands;

[AdminCommand(AdminFlags.Server)]
public sealed partial class WatchdogDeployCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "misfitsdeploy";
    public string Description => "Ask SS14.Watchdog to check for and stage the latest published build.";
    public string Help => "misfitsdeploy";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var deploy = _systems.GetEntitySystem<WatchdogDeploySystem>();
        shell.WriteLine(await deploy.RequestDeployAsync()
            ? "Watchdog deploy check requested."
            : "Watchdog deploy request failed or is not configured.");
    }
}

[AdminCommand(AdminFlags.Host)]
public sealed partial class WatchdogSuperDeployCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "misfitssuperdeploy";
    public string Description => "Host-only watchdog deploy command.";
    public string Help => "misfitssuperdeploy";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var deploy = _systems.GetEntitySystem<WatchdogDeploySystem>();
        shell.WriteLine(await deploy.RequestDeployAsync()
            ? "Host-level watchdog deploy check requested."
            : "Watchdog deploy request failed or is not configured.");
    }
}
