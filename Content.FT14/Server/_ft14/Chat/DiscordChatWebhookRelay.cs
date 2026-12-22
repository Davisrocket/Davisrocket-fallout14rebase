// #Cythisiax Added - fork port (Misfits MoMMILink.DiscordRelay.cs): posts in-game OOC and admin chat to Discord through
// the discord.ooc_webhook and discord.admin_chat_webhook webhooks, as "Name [In-Game OOC]" with a colored embed.
// Fallout14 keeps this and Codsworth's relay back in (ServerApi.DiscordRelay.cs) instead of Wizden's bot token
// DiscordChatLink, so leave discord.token and the ooc/admin discord_channel_id CVars empty or chat shows up twice.
// Webhook payloads allow no mentions, so nobody in game can ping @everyone.
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Content.Server.Discord;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.Server._ft14.Chat;

public sealed partial class DiscordChatWebhookRelay
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private DiscordWebhook _discordWebhook = default!;
    [Dependency] private ILogManager _logManager = default!;

    private const int OocEmbedColor = 0x3B82F6;
    private const int AdminEmbedColor = 0xF59E0B;
    private const int MaxDiscordUsernameLength = 80;
    private const int MaxDiscordDescriptionLength = 4000;

    private ISawmill _sawmill = default!;
    private WebhookIdentifier? _oocWebhook;
    private WebhookIdentifier? _adminChatWebhook;
    private string _serverName = string.Empty;

    [GeneratedRegex(@"^https://(?:(?:canary|ptb)\.)?discord\.com/api/webhooks/(\d+)/((?!.*/).*)$")]
    private static partial Regex DiscordWebhookRegex();

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("discord.chat_relay");
        _cfg.OnValueChanged(CCVars.DiscordOOCWebhook, url => _oocWebhook = ParseWebhook(url, "OOC"), true);
        _cfg.OnValueChanged(CCVars.DiscordAdminChatWebhook, url => _adminChatWebhook = ParseWebhook(url, "admin chat"), true);
        _cfg.OnValueChanged(Robust.Shared.CVars.GameHostName, name => _serverName = name, true);
    }

    public void RelayOoc(string sender, string message)
    {
        if (_oocWebhook is { } hook)
            _ = Relay(hook, "In-Game OOC", sender, message, OocEmbedColor);
    }

    public void RelayAdminChat(string sender, string message)
    {
        if (_adminChatWebhook is { } hook)
            _ = Relay(hook, "In-Game Admin", sender, message, AdminEmbedColor);
    }

    private WebhookIdentifier? ParseWebhook(string url, string relayName)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var match = DiscordWebhookRegex().Match(url.Trim());
        if (!match.Success)
        {
            _sawmill.Warning($"Could not parse the Discord webhook URL for the {relayName} relay.");
            return null;
        }

        return new WebhookIdentifier(match.Groups[1].Value, match.Groups[2].Value);
    }

    private async Task Relay(WebhookIdentifier hook, string title, string sender, string message, int color)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        try
        {
            var payload = new WebhookPayload
            {
                Username = Trim($"{sender} [{title}]", MaxDiscordUsernameLength),
                Embeds = new List<WebhookEmbed>
                {
                    new()
                    {
                        Description = Trim(message, MaxDiscordDescriptionLength),
                        Color = color,
                        Footer = string.IsNullOrWhiteSpace(_serverName)
                            ? null
                            : new WebhookEmbedFooter { Text = _serverName },
                    },
                },
            };

            var response = await _discordWebhook.CreateMessage(hook, payload);
            if (response.IsSuccessStatusCode)
                return;

            var content = await response.Content.ReadAsStringAsync();
            _sawmill.Warning($"Discord {title} relay returned status {(int) response.StatusCode}: {content}");
        }
        catch (Exception e)
        {
            _sawmill.Error($"Error while relaying {title} to Discord:\n{e}");
        }
    }

    private static string Trim(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..(maxLength - 3)] + "...";
    }
}
