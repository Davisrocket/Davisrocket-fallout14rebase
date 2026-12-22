// #Cythisiax Added - client console commands that open the persistent spawn windows. The fork opened them from buttons in the
// admin Server tab. That Wizden tab is not owned by this port step, so the windows are reachable from the console until the
// buttons are hooked in (see the needs note). The server still checks the Server admin flag on every request,
// so opening a window without it does nothing.
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Console;

namespace Content.Client._ft14.PersistentSpawn;

[UsedImplicitly]
public sealed partial class PersistentEntitySpawnCommand : IConsoleCommand
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    public string Command => "persistententityspawn";
    public string Description => "Opens the persistent entity spawn panel. Entities placed there survive round restarts.";
    public string Help => $"Usage: {Command}";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        _ui.GetUIController<PersistentEntitySpawnUIController>().ToggleWindow();
    }
}

[UsedImplicitly]
public sealed partial class PersistentTileSpawnCommand : IConsoleCommand
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    public string Command => "persistenttilespawn";
    public string Description => "Opens the persistent tile spawn panel. Tiles placed there survive round restarts.";
    public string Help => $"Usage: {Command}";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        _ui.GetUIController<PersistentTileSpawnUIController>().ToggleWindow();
    }
}

[UsedImplicitly]
public sealed partial class PersistentDecalSpawnCommand : IConsoleCommand
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    public string Command => "persistentdecalspawn";
    public string Description => "Opens the persistent decal spawn panel. Decals placed there survive round restarts.";
    public string Help => $"Usage: {Command}";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        _ui.GetUIController<PersistentDecalSpawnUIController>().ToggleWindow();
    }
}

[UsedImplicitly]
public sealed partial class AdminDecalPlacerCommand : IConsoleCommand
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    public string Command => "admindecalplacer";
    public string Description => "Opens the decal placer without needing sandbox. Decals placed there are NOT persistent.";
    public string Help => $"Usage: {Command}";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        _ui.GetUIController<AdminDecalPlacerUIController>().ToggleWindow();
    }
}
