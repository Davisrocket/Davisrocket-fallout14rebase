using Content.Server.Chat.Systems;
using Content.Shared.Administration;
using Content.Shared.Chat;
using Robust.Shared.Console;
using Robust.Shared.Enums;

namespace Content.Server.Chat.Commands
{
    [AnyCommand]
    internal sealed partial class MeCommand : LocalizedEntityCommands
    {
        [Dependency] private ChatSystem _chatSystem = default!;

        public override string Command => "me";

        public override void Execute(IConsoleShell shell, string argStr, string[] args)
        {
            if (shell.Player is not { } player)
            {
                shell.WriteError(Loc.GetString($"shell-cannot-run-command-from-server"));
                return;
            }

            if (player.Status != SessionStatus.InGame)
                return;

            if (player.AttachedEntity is not {} playerEntity)
            {
                shell.WriteError(Loc.GetString($"shell-must-be-attached-to-entity"));
                return;
            }

            if (args.Length < 1)
                return;

            // #Cythisiax Edited - "/me" typed in chat runs as a console command, whose argument parsing eats quote marks.
            // The chat box's emote channel sends one escaped argument, so keep that; otherwise use the raw text.
            var raw = argStr.Length > Command.Length ? argStr[Command.Length..].Trim() : string.Empty;
            var message = args.Length == 1 && raw.StartsWith('"') && raw.EndsWith('"')
                ? args[0].Trim()
                : raw;
            if (string.IsNullOrEmpty(message))
                return;

            _chatSystem.TrySendInGameICMessage(playerEntity, message, InGameICChatType.Emote, ChatTransmitRange.Normal, false, shell, player);
        }
    }
}
