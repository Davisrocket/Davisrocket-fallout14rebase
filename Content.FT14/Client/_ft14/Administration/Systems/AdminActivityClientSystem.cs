// #Cythisiax Added - ported from fork Content.Client/_Misfits/Administration/Systems/MisfitsAdminActivityClientSystem.cs
// Client-side system for the Staff Panel "Activity Log" button.
// Provides a typed wrapper around RaiseNetworkEvent so the StaffTab control can trigger it.
using Content.Shared._ft14.Administration;

namespace Content.Client._ft14.Administration.Systems;

public sealed partial class AdminActivityClientSystem : EntitySystem
{
    /// <summary>
    /// Asks the server to open the admin log window with the admin-action types preselected.
    /// </summary>
    public void RequestActivityLog()
    {
        RaiseNetworkEvent(new OpenAdminActivityLogMsg());
    }
}
