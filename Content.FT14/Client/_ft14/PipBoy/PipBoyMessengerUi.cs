// Pip-Boy messenger program: the old NanoChat screen on top of the Pip-Boy network.
using Content.Client.UserInterface.Fragments;
using Content.Shared._ft14.PipBoy;
using Content.Shared.CartridgeLoader;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.PipBoy;

public sealed partial class PipBoyMessengerUi : UIFragment
{
    private PipBoyMessengerUiFragment? _fragment;
    private BoundUserInterface? _owner;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        if (_fragment is { Disposed: false } && ReferenceEquals(_owner, userInterface))
            return;

        _owner = userInterface;
        _fragment = userInterface.CreateDisposableControl<PipBoyMessengerUiFragment>();
        _fragment.Loader = IoCManager.Resolve<IEntityManager>().GetNetEntity(userInterface.Owner);

        _fragment.OnSendMessage += (type, number, content, job) =>
        {
            var msg = new PipBoyHubUiMessageEvent(type, number, null, content, job);
            userInterface.SendMessage(new CartridgeUiMessage(msg));
        };
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is PipBoyHubUiState cast)
            _fragment?.UpdateState(cast);
    }
}
