// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/Commands/RerollRequisitionsRequestsCommand.cs
using Content.Server._ft14.Requisitions;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ft14.Administration.Commands;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class RerollRequisitionsRequestsCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _sysManager = default!;

    public string Command => "reqrerollall";
    public string Description => "Force rerolls every randomized requisitions request board slot.";
    public string Help => "reqrerollall";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var requisitions = _sysManager.GetEntitySystem<RequisitionsSystem>();
        var rerolled = requisitions.DebugRerollAllRandomRequests();
        shell.WriteLine($"Rerolled {rerolled} requisitions request board slot(s).");
    }
}
