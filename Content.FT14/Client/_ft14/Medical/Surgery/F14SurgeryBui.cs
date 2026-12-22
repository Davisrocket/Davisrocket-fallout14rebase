// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Surgery;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.Medical.Surgery;

/// <summary>Draws the server's <see cref="F14SurgeryBuiState"/> and sends back the chosen step.</summary>
[UsedImplicitly]
public sealed partial class F14SurgeryBui : BoundUserInterface
{
    private F14SurgeryWindow? _window;

    public F14SurgeryBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<F14SurgeryWindow>();
        _window.OnStepChosen += (part, surgery, step) =>
            SendMessage(new F14SurgeryStepChosenMessage(part, surgery, step));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is F14SurgeryBuiState surgeryState)
            _window?.SetState(surgeryState);
    }
}
