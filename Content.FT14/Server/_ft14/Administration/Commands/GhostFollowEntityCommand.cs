// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/Commands/GhostFollowEntityCommand.cs
// Ghost-follow console command: if the caller is a ghost, follow a target entity by NetEntity ID.
// Admins are still auto-aghosted first so the admin menu keeps its current behavior.
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Shared.Follower;
using Content.Shared.Ghost.Components;
using Robust.Server.Console;
using Robust.Shared.Console;
using Robust.Shared.Map;

namespace Content.Server._ft14.Administration.Commands;

[AnyCommand]
public sealed partial class GhostFollowEntityCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IServerConsoleHost _consoleHost = default!;

    public string Command => "ghostfollow";
    public string Description => "Makes your ghost follow the given entity.";
    public string Help => "ghostfollow <net entity id>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var player = shell.Player;
        if (player == null)
        {
            shell.WriteError("Only players can use this command.");
            return;
        }

        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        if (!NetEntity.TryParse(args[0], out var netEnt) || !_entManager.TryGetEntity(netEnt, out var target))
        {
            shell.WriteError($"Could not find entity with ID '{args[0]}'.");
            return;
        }

        if (target is not { } targetUid)
        {
            shell.WriteError($"Could not find entity with ID '{args[0]}'.");
            return;
        }

        if (player.AttachedEntity is not { } followerUid ||
            !_entManager.HasComponent<GhostComponent>(followerUid))
        {
            if (_adminManager.HasAdminFlag(player, AdminFlags.Admin))
            {
                _consoleHost.ExecuteCommand(player, "aghost");
                if (player.AttachedEntity is not { } aghostUid ||
                    !_entManager.HasComponent<GhostComponent>(aghostUid))
                {
                    shell.WriteError("You must be a ghost to use this command.");
                    return;
                }

                followerUid = aghostUid;
            }
            else
            {
                shell.WriteError("You must be a ghost to use this command.");
                return;
            }
        }

        // Following something in nullspace, or with a ghost stuck there, crashed the command.
        if (!_entManager.TryGetComponent(targetUid, out TransformComponent? targetXform) ||
            targetXform.MapID == MapId.Nullspace ||
            !_entManager.TryGetComponent(followerUid, out TransformComponent? followerXform) ||
            followerXform.MapID == MapId.Nullspace)
        {
            shell.WriteError("That target can't be followed right now.");
            return;
        }

        if (_entManager.TrySystem<FollowerSystem>(out var follower))
            follower.StartFollowingEntity(followerUid, targetUid);
        else
            shell.WriteError("Could not start following the target.");
    }
}
