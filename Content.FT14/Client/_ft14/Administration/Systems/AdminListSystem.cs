// #Cythisiax Added - ported from fork Content.Client/_Misfits/Administration/Systems/AdminListSystem.cs
// Client-side system that receives the admin list event and opens the popup.
using Content.Client._ft14.Administration.UI;
using Content.Shared._ft14.Administration;

namespace Content.Client._ft14.Administration.Systems;

public sealed partial class AdminListSystem : EntitySystem
{
    private AdminListWindow? _window;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<AdminListEvent>(OnAdminListReceived);
    }

    private void OnAdminListReceived(AdminListEvent ev)
    {
        // Close any existing window before opening a new one
        if (_window is { Disposed: false })
        {
            _window.Close();
        }

        _window = new AdminListWindow();
        _window.Populate(ev);
        _window.OpenCentered();
    }
}
