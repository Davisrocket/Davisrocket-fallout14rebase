// #Cythisiax Added - ported from fork Content.Client/JoinQueue/JoinQueueManager.cs
using Content.Shared._ft14.JoinQueue;
using Robust.Client.State;
using Robust.Shared.Network;

namespace Content.Client._ft14.JoinQueue;

public sealed partial class JoinQueueManager
{
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private IStateManager _state = default!;

    public void Initialize()
    {
        _net.RegisterNetMessage<QueueUpdateMessage>(OnQueueUpdate);
    }

    private void OnQueueUpdate(QueueUpdateMessage msg)
    {
        if (_state.CurrentState is not QueueState)
            _state.RequestStateChange<QueueState>();

        ((QueueState) _state.CurrentState).OnQueueUpdate(msg);
    }
}
