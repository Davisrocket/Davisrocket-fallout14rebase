// #Cythisiax Added - ported from fork Content.Server/Ghost/ReturnToBodyEui.cs (callback overload). Wizden's ReturnToBodyEui has no accept callback, so this is a separate _ft14 EUI for the consent-gated revive.
using Robust.Shared.Network;
using Content.Server.EUI;
using Content.Shared.Eui;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Robust.Shared.Player;

namespace Content.Server._ft14.Medical;

public sealed class ResuscitationReturnToBodyEui : BaseEui
{
    private readonly SharedMindSystem _mindSystem;
    private readonly ISharedPlayerManager _player;
    private readonly NetUserId? _userId;

    // Runs the consent-gated revive when the ghost accepts.
    private readonly Action? _onAccept;

    // Runs once the prompt closes for any reason, true if they said yes.
    private readonly Action<bool>? _onClosed;
    private bool _accepted;

    public ResuscitationReturnToBodyEui(MindComponent mind, SharedMindSystem mindSystem, ISharedPlayerManager player, Action? onAccept, Action<bool>? onClosed = null)
    {
        _mindSystem = mindSystem;
        _player = player;
        _userId = mind.UserId;
        _onAccept = onAccept;
        _onClosed = onClosed;
    }

    public override void Closed()
    {
        base.Closed();
        _onClosed?.Invoke(_accepted);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is not ReturnToBodyMessage choice ||
            !choice.Accepted)
        {
            Close();
            return;
        }

        _accepted = true;
        _onAccept?.Invoke();

        if (_userId is { } userId && _player.TryGetSessionById(userId, out var session))
            _mindSystem.UnVisit(session);

        Close();
    }
}
