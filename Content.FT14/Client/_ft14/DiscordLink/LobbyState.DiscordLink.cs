// #Cythisiax Added - fork port: the lobby's Link Discord button. Pressing it asks the server for a link code,
// and the button shows the code (or that the Discord is already linked).
using Content.Client._ft14.DiscordLink;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby;

public sealed partial class LobbyState
{
    [Dependency] private MisfitsDiscordLinkManager _discordLink = default!;

    private void StartupDiscordLink()
    {
        if (Lobby == null)
            return;

        Lobby.CharacterPreview.LinkDiscordButton.OnPressed += OnLinkDiscordPressed;
        _discordLink.LinkStatusChanged += OnDiscordLinkStatusChanged;
        OnDiscordLinkStatusChanged(_discordLink.IsLinked, null);
        _discordLink.RequestStatus();
    }

    private void ShutdownDiscordLink()
    {
        if (Lobby != null)
            Lobby.CharacterPreview.LinkDiscordButton.OnPressed -= OnLinkDiscordPressed;

        _discordLink.LinkStatusChanged -= OnDiscordLinkStatusChanged;
    }

    private void OnLinkDiscordPressed(BaseButton.ButtonEventArgs args)
    {
        _discordLink.BeginLink();
    }

    private void OnDiscordLinkStatusChanged(bool linked, string? status)
    {
        if (Lobby == null)
            return;

        Lobby.CharacterPreview.LinkDiscordButton.Text = linked
            ? Loc.GetString("lobby-character-preview-panel-discord-linked-button")
            : status ?? Loc.GetString("lobby-character-preview-panel-link-discord-button");
        Lobby.CharacterPreview.LinkDiscordButton.Disabled = linked;
    }
}
