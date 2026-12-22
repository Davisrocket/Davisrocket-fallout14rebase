// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Client.UserInterface.Screens;
using Content.Client.UserInterface.Systems.Alerts.Widgets;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Client.UserInterface.Systems.Hotbar.Widgets;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._ft14.Medical.Targeting;

/// <summary>
/// Puts the targeting doll and the limb status doll on whichever game screen is loaded, and keeps them current.
/// </summary>
public sealed partial class F14TargetingUIController : UIController, IOnSystemChanged<F14TargetingClientSystem>
{
    private F14TargetingClientSystem? _system;
    private F14TargetingControl? _targeting;
    private F14LimbDoll? _status;
    private AlertsUI? _alerts;

    public override void Initialize()
    {
        base.Initialize();

        var gameplayStateLoad = UIManager.GetUIController<GameplayStateLoadController>();
        gameplayStateLoad.OnScreenLoad += OnScreenLoad;
        gameplayStateLoad.OnScreenUnload += OnScreenUnload;
    }

    public void OnSystemLoaded(F14TargetingClientSystem system)
    {
        _system = system;
        system.Changed += Refresh;
        Refresh();
    }

    public void OnSystemUnloaded(F14TargetingClientSystem system)
    {
        system.Changed -= Refresh;
        _system = null;
        Refresh();
    }

    private void OnScreenLoad()
    {
        OnScreenUnload();

        if (UIManager.ActiveScreen is not { } screen)
            return;

        // With separated chat the HUD corner is the viewport's, not the screen's.
        LayoutContainer host = screen;
        if (screen is SeparatedChatGameScreen)
            host = screen.FindControl<LayoutContainer>("ViewportContainer");

        _targeting = new F14TargetingControl();
        _targeting.ZonePressed += zone => _system?.SelectZone(zone);
        host.AddChild(_targeting);

        // As live, drawn over the hotbar and under the chat and alerts.
        if (screen.GetWidget<HotbarGui>() is { } hotbar && hotbar.Parent == host)
            _targeting.SetPositionInParent(hotbar.GetPositionInParent() + 1);

        LayoutContainer.SetAnchorAndMarginPreset(_targeting, LayoutContainer.LayoutPreset.BottomRight, margin: 5);

        _alerts = screen.GetWidget<AlertsUI>();
        if (_alerts != null)
        {
            _status = new F14LimbDoll(64)
            {
                HorizontalAlignment = Control.HAlignment.Right,
                VerticalAlignment = Control.VAlignment.Top,
            };
            _alerts.AddChild(_status);
            _alerts.AlertContainer.OnResized += PlaceStatus;
            PlaceStatus();
        }

        Refresh();
    }

    private void OnScreenUnload()
    {
        if (_alerts != null)
            _alerts.AlertContainer.OnResized -= PlaceStatus;

        _targeting?.Orphan();
        _status?.Orphan();
        _targeting = null;
        _status = null;
        _alerts = null;
    }

    /// <summary>Keeps the limb doll just under the last alert.</summary>
    private void PlaceStatus()
    {
        if (_alerts != null && _status != null)
            _status.Margin = new Thickness(0, _alerts.AlertContainer.Height, 0, 0);
    }

    private void Refresh()
    {
        var component = _system?.GetLocalTargeting();

        if (_targeting != null)
        {
            _targeting.Visible = component != null;
            if (component != null)
                _targeting.SetZone(component.Zone);
        }

        if (_status != null)
        {
            _status.Visible = component != null;
            if (component != null)
                _status.SetStatus(component.Status);
        }
    }
}
