// #Cythisiax Added - the fork made `playglobalsound` with no arguments open a file picker. Wizden's PlayGlobalSoundCommand
// is left alone, this separate command does the same thing and the Loremaster tab button runs it.
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ft14.Administration;

[AdminCommand(AdminFlags.Fun)]
public sealed partial class UploadGlobalSoundCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "uploadglobalsound";
    public string Description => "Pick an OGG, PCM WAV or MP3 file (20 MB max) on your PC and play it for everyone.";
    public string Help => "uploadglobalsound";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player == null)
        {
            shell.WriteError("This command can only be run by a player with a client.");
            return;
        }

        _entManager.System<LoreMasterAudioSystem>().PromptGlobalUpload(shell.Player);
        shell.WriteLine("Select an OGG, PCM WAV, or MP3 file (20 MB max) to play globally.");
    }
}
