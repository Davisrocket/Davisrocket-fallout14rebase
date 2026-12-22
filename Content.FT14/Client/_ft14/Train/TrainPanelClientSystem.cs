// #Cythisiax Added - Client side of the train panel in the admin Staff tab.
using Content.Shared._ft14.Train;

namespace Content.Client._ft14.Train;

/// <summary>
/// Passes the train panel's button presses to the server, and hands the server's answers back to the panel.
/// </summary>
public sealed class TrainPanelClientSystem : EntitySystem
{
    /// <summary>
    /// Fires whenever the server says where the train is.
    /// </summary>
    public event Action<TrainPanelStateEvent>? StateReceived;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<TrainPanelStateEvent>(OnState);
    }

    private void OnState(TrainPanelStateEvent ev)
    {
        StateReceived?.Invoke(ev);
    }

    // #Cythisiax Edited - console is set when the panel is open on the conductor's console
    public void RequestState(NetEntity? console = null)
    {
        RaiseNetworkEvent(new TrainPanelRequestEvent(console));
    }

    public void SendTrain(TrainPlace place, NetEntity? console = null)
    {
        RaiseNetworkEvent(new TrainPanelSendEvent(place, console));
    }

    public void LoadTrain()
    {
        RaiseNetworkEvent(new TrainPanelLoadEvent());
    }
}
