// #Cythisiax Added - fork port: ahelp replies typed by staff in a Codsworth ahelp thread on Discord.
// ServerApi's /admin/actions/send_bwoink calls this. Wizden's BwoinkSystem only takes replies from players in game,
// so this sends the reply to the player and online admins with a (D) mark, and can add it to the Discord ahelp
// relay message so the thread starter shows the whole talk.
using Content.Shared.CCVar;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Server.Administration.Systems;

public sealed partial class BwoinkSystem
{
    private const string DiscordReplyMark = "(D) ";
    private const string DiscordReplyDefaultColor = "red";

    /// <summary>
    ///     Sends an ahelp reply that came from Discord.
    /// </summary>
    /// <param name="target">The player whose ahelp this answers.</param>
    /// <param name="senderName">The staff member's Discord name.</param>
    /// <param name="roleName">Their top staff role, shown like an admin title.</param>
    /// <param name="roleColor">That role's hex color, falls back to red.</param>
    /// <param name="text">The reply.</param>
    /// <param name="userOnly">Only the player sees it, online admins don't.</param>
    /// <param name="updateWebhook">Add the reply to the Discord ahelp relay message too.</param>
    public void SendDiscordReply(
        NetUserId target,
        string senderName,
        string? roleName,
        string? roleColor,
        string text,
        bool userOnly,
        bool updateWebhook)
    {
        _activeConversations[target] = DateTime.Now;

        // tickets treat a Discord reply as the fork does: it opens a ticket if there is none, never claims one, and is
        // dropped during the cooldown after a resolve
        if (!TryOpenTicket(target, senderName))
            return;

        if (text.Length > MessageLengthCap)
            text = text[..MessageLengthCap] + TooLongText;

        var color = !string.IsNullOrWhiteSpace(roleColor) && Color.TryFromHex(roleColor, out var parsed)
            ? parsed.ToHex()
            : DiscordReplyDefaultColor;

        var prefix = _config.GetCVar(CCVars.AhelpAdminPrefix) && !string.IsNullOrWhiteSpace(roleName)
            ? $"[bold]\\[{FormattedMessage.EscapeText(roleName)}\\][/bold] "
            : string.Empty;

        var escapedText = FormattedMessage.EscapeText(text);
        var adminLine = $"{DiscordReplyMark}[color={color}]{prefix}{FormattedMessage.EscapeText(senderName)}[/color]: {escapedText}";

        var admins = GetTargetAdmins();
        var adminMsg = new BwoinkTextMessage(target, SystemUserId, adminLine);
        RecordTicketMessage(adminMsg, senderName, true, text);
        if (!userOnly)
        {
            foreach (var channel in admins)
            {
                RaiseNetworkEvent(adminMsg, channel);
            }
        }

        if (_playerManager.TryGetSessionById(target, out var session) && !admins.Contains(session.Channel))
        {
            // the same name hiding Wizden does for in game admin replies
            var playerLine = _overrideClientName == string.Empty
                ? adminLine
                : $"{DiscordReplyMark}[color={color}]{prefix}{FormattedMessage.EscapeText(_overrideClientName)}[/color]: {escapedText}";
            RaiseNetworkEvent(new BwoinkTextMessage(target, SystemUserId, playerLine), session.Channel);
        }

        if (!updateWebhook || _webhookUrl == string.Empty)
            return;

        if (!_messageQueues.ContainsKey(target))
            _messageQueues[target] = new Queue<DiscordRelayedData>();

        var name = $"{senderName} (Discord)";
        var str = text;
        if (name.Length + str.Length + _maxAdditionalChars > DescriptionMax)
            str = str[..Math.Max(0, DescriptionMax - _maxAdditionalChars - name.Length)];

        var messageParams = new AHelpMessageParams(
            name,
            str,
            true,
            _gameTicker.RoundDuration().ToString("hh\\:mm\\:ss"),
            _gameTicker.RunLevel,
            playedSound: true,
            noReceivers: GetNonAfkAdmins().Count == 0);
        _messageQueues[target].Enqueue(GenerateAHelpMessage(messageParams));
    }
}
