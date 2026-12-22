// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/Commands/PlayersCommand.cs
using Content.Server._ft14.Administration.Systems;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ft14.Administration.Commands;

/// <summary>
/// Player-accessible alias for the staff window shown by /admins.
/// </summary>
[AnyCommand]
public sealed partial class PlayersCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "players";
    public string Description => "Shows online staff and the connected player count.";
    public string Help => "Usage: players";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player == null)
        {
            shell.WriteError("This command can only be run by a player.");
            return;
        }

        var system = _systems.GetEntitySystem<AdminListSystem>();
        system.SendAdminList(shell.Player);
    }
}
