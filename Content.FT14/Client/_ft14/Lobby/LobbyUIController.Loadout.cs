// #Cythisiax Added - opens character setup on the Loadout tab for one role, for the loadout reminder's Customize button
namespace Content.Client.Lobby;

public sealed partial class LobbyUIController
{
    public void OpenLoadoutFor(string job)
    {
        if (_stateManager.CurrentState is not LobbyState lobby)
            return;

        lobby.SwitchState(UI.LobbyGui.LobbyGuiState.CharacterSetup);
        _profileEditor?.OpenLoadoutFor(job);
    }
}
