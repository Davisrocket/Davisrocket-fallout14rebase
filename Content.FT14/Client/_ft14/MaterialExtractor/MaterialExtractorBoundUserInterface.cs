// #Cythisiax Edited - ported onto Wizden: CreateWindowCenteredLeft already opens the window, so the extra OpenCenteredLeft call is gone
using Content.Shared._ft14.MaterialExtractor;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.MaterialExtractor;

public sealed class MaterialExtractorBoundUserInterface : BoundUserInterface
{
    private MaterialExtractorWindow? _window;

    public MaterialExtractorBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindowCenteredLeft<MaterialExtractorWindow>();
        _window.OnStart += () => SendMessage(new MaterialExtractorStartMessage());
        _window.OnStop += () => SendMessage(new MaterialExtractorStopMessage());
        _window.OnEjectFuel += () => SendMessage(new MaterialExtractorEjectFuelMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is MaterialExtractorUiState extractorState)
            _window?.Update(extractorState);
    }
}
