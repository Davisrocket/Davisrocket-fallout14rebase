// #Cythisiax Added - yes/no confirmation dialog on top of Wizden's QuickDialog, used by the sentry bot flatpack.
// Wizden's client draws its own OK and Cancel buttons, so the fork's custom button text is not carried over.

using Content.Shared.Administration;
using Robust.Shared.Player;

namespace Content.Server.Administration;

public sealed partial class QuickDialogSystem
{
    /// <summary>
    /// Opens a dialog with no input fields, only OK and Cancel.
    /// </summary>
    public void OpenConfirmationDialog(ICommonSession session, string title, Action approveAction, Action? denyAction = null)
    {
        OpenDialogInternal(
            session,
            title,
            new List<QuickDialogEntry>(),
            QuickDialogButtonFlag.OkButton | QuickDialogButtonFlag.CancelButton,
            _ => approveAction.Invoke(),
            denyAction ?? (() => { }));
    }
}
