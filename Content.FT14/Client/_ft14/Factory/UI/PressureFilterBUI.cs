// #Cythisiax Added - ported from fork Content.Client/_Misfits/Factory/UI/PressureFilterBUI.cs
// SPDX-License-Identifier: AGPL-3.0-or-later
// Adapted from Goob Station / Trauma Station

using Content.Shared._ft14.Factory.Filters;

namespace Content.Client._ft14.Factory.UI;

public sealed class PressureFilterBUI : BoundUserInterface
{
    private PressureFilterWindow? _window;

    public PressureFilterBUI(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PressureFilterWindow>();
        _window.SetEntity(Owner);
        _window.OnSetMin += min => SendPredictedMessage(new PressureFilterSetMinMessage(min));
        _window.OnSetMax += max => SendPredictedMessage(new PressureFilterSetMaxMessage(max));
    }
}
