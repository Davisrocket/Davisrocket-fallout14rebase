using Content.Client.Administration.Systems;
using Robust.Shared.GameObjects;
using Content.Client.Ghost;
using Content.Shared.Chat;
using Robust.Client.Console;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Chat;

/// <summary>
/// Appends [Info] (aghost only) and [Ghost] (any ghost) links after chat lines, as the live fork did.
/// [Ghost] runs the existing server command "ghostfollow"; [Info] runs "playerpanel". No new network messages.
/// </summary>
public static class GhostChatLinks
{
    private const string GhostPrefix = "chatghost:";
    private const string InfoPrefix = "chatinfo:";

    public static void Append(FormattedMessage formatted, ChatMessage msg, IEntityManager ent)
    {
        if (msg.SenderEntity == default || msg.SenderEntity == NetEntity.Invalid)
            return;

        if (msg.Channel is not (ChatChannel.Local or ChatChannel.Emotes or ChatChannel.LOOC
            or ChatChannel.Radio or ChatChannel.Dead or ChatChannel.Whisper))
            return;

        var ghost = ent.System<GhostSystem>();
        if (!ghost.IsGhost)
            return;

        if (ghost.Player?.CanGhostInteract == true)
        {
            foreach (var info in ent.System<AdminSystem>().PlayerList)
            {
                if (info.NetEntity != msg.SenderEntity)
                    continue;

                formatted.AddText(" ");
                AddLink(formatted, "[Info]", InfoPrefix + info.Username);
                break;
            }
        }

        formatted.AddText(" ");
        AddLink(formatted, "[Ghost]", GhostPrefix + msg.SenderEntity);
    }

    private static void AddLink(FormattedMessage formatted, string text, string link)
    {
        var attrs = new Dictionary<string, MarkupParameter> { ["link"] = new MarkupParameter(link) };
        formatted.PushTag(new MarkupNode("adminlink", new MarkupParameter(text), attrs), selfClosing: true);
    }

    /// <returns>true if the link was one of ours and was handled.</returns>
    public static bool TryHandle(string link, IClientConsoleHost console)
    {
        if (link.StartsWith(InfoPrefix))
            console.ExecuteCommand($"playerpanel \"{link[InfoPrefix.Length..]}\"");
        else if (link.StartsWith(GhostPrefix))
            console.ExecuteCommand($"ghostfollow {link[GhostPrefix.Length..]}");
        else
            return false;

        return true;
    }
}
