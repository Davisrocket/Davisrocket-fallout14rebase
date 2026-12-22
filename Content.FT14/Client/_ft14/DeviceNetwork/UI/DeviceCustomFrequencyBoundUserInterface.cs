// Ported from fork Content.Client/_Goobstation/DeviceNetwork/UI (AGPL-3.0-or-later)
using Content.Shared._ft14.DeviceNetwork;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.DeviceNetwork.UI;

public sealed class DeviceCustomFrequencyBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private DeviceCustomFrequencyWindow? _window;

    public DeviceCustomFrequencyBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<DeviceCustomFrequencyWindow>();
        _window.OnFrequencyChanged += OnFrequencyChanged;

        if (!EntMan.TryGetComponent(Owner, out DeviceCustomFrequencyComponent? deviceCustom))
            return;

        _window.MinFrequency = deviceCustom.MinFrequency;
        _window.MaxFrequency = deviceCustom.MaxFrequency;

        if (deviceCustom.FrequencyChange)
            _window.EnsureSpin(0);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (_window == null || state is not DeviceCustomFrequencyUserInterfaceState cast)
            return;

        if (cast.Frequency != null)
            _window.EnsureSpin(cast.Frequency.Value);
    }

    private void OnFrequencyChanged(uint value)
    {
        SendMessage(new DeviceCustomFrequencyChangeMessage(value));
    }
}
