// #Misfits Add - PipBoy Contacts UIFragment wrapper for the CartridgeLoader.
// #Cythisiax Edited - promoted from F14Pending. The fragment is made through CreateDisposableControl so it dies with the PDA window,
// and Setup keeps the fragment already on screen: Wizden's CartridgeLoaderBoundUserInterface calls Setup again on every refresh of the
// loader state but ignores the new control when the type is the same, so a fresh fragment each time would never be shown or updated.
using Content.Client.UserInterface.Fragments;
using Content.Shared._ft14.PipBoy;
using Content.Shared.CartridgeLoader;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.PipBoy;

public sealed partial class PipBoyContactsUi : UIFragment
{
    private PipBoyContactsUiFragment? _fragment;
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
        _fragment = userInterface.CreateDisposableControl<PipBoyContactsUiFragment>();
        _fragment.Loader = IoCManager.Resolve<IEntityManager>().GetNetEntity(userInterface.Owner);

        _fragment.OnSendMessage += (type, targetNumber, groupId, content) =>
        {
            var msg = new PipBoyHubUiMessageEvent(type, targetNumber, groupId, content);
            var wrapper = new CartridgeUiMessage(msg);
            userInterface.SendMessage(wrapper);
        };
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is PipBoyHubUiState cast)
            _fragment?.UpdateState(cast);
    }
}
