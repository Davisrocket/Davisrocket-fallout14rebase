using Content.Client._ft14.TribalHunt.UI;
using Content.Shared._ft14.TribalHunt;

namespace Content.Client._ft14.TribalHunt;

/// <summary>
/// Receives tribal hunt UI state updates and keeps the hunt window synchronized.
/// </summary>
public sealed class TribalHuntClientSystem : EntitySystem
{
    private TribalHuntWindow? _window;
    private TribalHuntUiState _latestState = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<TribalHuntUiUpdateEvent>(OnUiUpdate);
        SubscribeNetworkEvent<TribalHuntToggleWindowEvent>(OnToggleWindow);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _window?.Close();
        _window = null;
    }

    private void OnUiUpdate(TribalHuntUiUpdateEvent msg)
    {
        _latestState = msg.State;

        // #Cythisiax Changed - nothing to draw while the window is closed, it reads the state when it opens
        if (_window is { IsOpen: true })
            _window.UpdateState(_latestState);
    }

    private void OnToggleWindow(TribalHuntToggleWindowEvent msg)
    {
        if (_window is { IsOpen: true })
        {
            _window.Close();
            return;
        }

        if (_window == null)
        {
            _window = new TribalHuntWindow();
            _window.JoinPressed += OnJoinPressed;
        }

        _window.UpdateState(_latestState);
        _window.OpenCentered();
    }

    private void OnJoinPressed()
    {
        RaiseNetworkEvent(new TribalHuntJoinRequestEvent());
    }
}
