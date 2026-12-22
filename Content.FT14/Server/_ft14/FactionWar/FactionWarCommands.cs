// #Cythisiax Added - admin war commands as [AdminCommand] classes so in-game admins can run them.
// The in-system IsAdmin checks are kept as a second guard.
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ft14.FactionWar;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class WarEndConsoleCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _sysMan = default!;

    public string Command => "warend";
    public string Description => "Forcibly end an active war between two players.";
    public string Help => "warend <player1_name_or_uid> <player2_name_or_uid>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
        => _sysMan.GetEntitySystem<FactionWarSystem>().WarEndCommand(shell, argStr, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class ForceWarConsoleCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _sysMan = default!;

    public string Command => "forcewar";
    public string Description => "Force-declare a war between two players (admin, bypasses cooldown).";
    public string Help => "forcewar <player1_name_or_uid> <player2_name_or_uid> [reason...]";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
        => _sysMan.GetEntitySystem<FactionWarSystem>().ForceWarCommand(shell, argStr, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class ForceWarJoinConsoleCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _sysMan = default!;

    public string Command => "forcewarjoin";
    public string Description => "Force a player into the same war side as another player.";
    public string Help => "forcewarjoin <target_username> <ally_username>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
        => _sysMan.GetEntitySystem<FactionWarSystem>().ForceWarJoinCommand(shell, argStr, args);

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        => _sysMan.GetEntitySystem<FactionWarSystem>().ForceWarJoinCompletion(shell, args);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class ForceObserveWarConsoleCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _sysMan = default!;

    public string Command => "forceobservewar";
    public string Description => "Observe a war from a participant's perspective. See overlay tags without getting one yourself.";
    public string Help => "forceobservewar <observer_username> <war_participant_username>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
        => _sysMan.GetEntitySystem<FactionWarSystem>().ForceObserveWarCommand(shell, argStr, args);

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        => _sysMan.GetEntitySystem<FactionWarSystem>().ForceObserveWarCompletion(shell, args);
}
