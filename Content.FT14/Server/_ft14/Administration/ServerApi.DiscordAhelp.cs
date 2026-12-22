// #Cythisiax Added - fork port: ahelp replies from Discord. Codsworth (the Fallout14 Discord bot) opens a thread for each
// ahelp the game relays, and what staff type in that thread comes here and goes to the player as an admin reply.
// Same admin.api_token check as the rest of the server API. Codsworth only knows the player's name from the relay,
// so PlayerName works when Guid is empty. 422 means the player isn't online.
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Content.Server.Administration.Systems;
using Robust.Server.ServerStatus;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.Administration;

public sealed partial class ServerApi
{
    private void RegisterDiscordAhelpHandlers()
    {
        RegisterHandler(HttpMethod.Post, "/admin/actions/send_bwoink", ActionSendBwoink);
    }

    private async Task ActionSendBwoink(IStatusHandlerContext context)
    {
        var body = await ReadJson<BwoinkActionBody>(context);
        if (body == null)
            return;

        var text = body.Text.Trim();
        var sender = body.Username.ReplaceLineEndings(" ").Trim();
        if (text.Length == 0 || sender.Length == 0)
        {
            await RespondBadRequest(context, "Missing text or sender");
            return;
        }

        if (sender.Length > 64)
            sender = sender[..64];

        await RunOnMainThread(async () =>
        {
            ICommonSession? player = null;
            var found = body.Guid != Guid.Empty
                ? _playerManager.TryGetSessionById(new NetUserId(body.Guid), out player)
                : !string.IsNullOrWhiteSpace(body.PlayerName) && _playerManager.TryGetSessionByUsername(body.PlayerName, out player);
            if (!found || player == null)
            {
                await RespondError(
                    context,
                    ErrorCode.PlayerNotFound,
                    HttpStatusCode.UnprocessableContent,
                    "Player not found");
                return;
            }

            _entitySystemManager.GetEntitySystem<BwoinkSystem>().SendDiscordReply(
                player.UserId,
                sender,
                body.RoleName,
                body.RoleColor,
                text,
                body.UserOnly,
                body.WebhookUpdate);

            await RespondOk(context);
        });
    }

    private sealed class BwoinkActionBody
    {
        public required string Text { get; init; }
        public required string Username { get; init; }
        public Guid Guid { get; init; }
        public string? PlayerName { get; init; }
        public bool UserOnly { get; init; }
        public bool WebhookUpdate { get; init; }
        public string? RoleName { get; init; }
        public string? RoleColor { get; init; }
    }
}
