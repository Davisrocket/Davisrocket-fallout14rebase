using Content.Shared._ft14.Mortar;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Client.UserInterface.Controls;
using Robust.Client.ResourceManagement; // #Cythisiax Added - loads the aiming map picture
using Robust.Shared.Utility; // #Cythisiax Added

namespace Content.Client._ft14.Mortar;

public sealed class MortarBui(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private MortarWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<MortarWindow>();

        Refresh();

        static int Parse(FloatSpinBox spinBox)
        {
            return (int) spinBox.Value;
        }

        static void SetSpinBox(FloatSpinBox spinBox, int limit, int value)
        {
            spinBox.Value = value;
            spinBox.OnValueChanged += args =>
            {
                var clamped = Math.Clamp(args.Value, -limit, limit);
                if (Math.Abs(clamped - args.Value) > 0.01f)
                    spinBox.Value = clamped;
            };
        }

        if (EntMan.TryGetComponent(Owner, out MortarComponent? mortar))
        {
            SetSpinBox(_window.TargetX, mortar.MaxTarget, mortar.Target.X);
            SetSpinBox(_window.TargetY, mortar.MaxTarget, mortar.Target.Y);
            SetSpinBox(_window.DialX, mortar.MaxDial, mortar.Dial.X);
            SetSpinBox(_window.DialY, mortar.MaxDial, mortar.Dial.Y);

            _window.SetButton.OnPressed += _ => SendPredictedMessage(new MortarSetBuiMsg(
                (Parse(_window.TargetX), Parse(_window.TargetY)),
                (Parse(_window.DialX), Parse(_window.DialY))));

            _window.CameraButton.OnPressed += _ =>
                SendMessage(new MortarCameraBuiMsg());

            // #Cythisiax Added - clicking the map puts that tile in the target boxes and clears the offset,
            // so the crosshair sits right where the player clicked. Set Aim still has to be pressed
            _window.AimMap.OnTargetPicked += tile =>
            {
                if (_window is not { } window)
                    return;

                window.TargetX.Value = Math.Clamp(tile.X, -mortar.MaxTarget, mortar.MaxTarget);
                window.TargetY.Value = Math.Clamp(tile.Y, -mortar.MaxTarget, mortar.MaxTarget);
                window.DialX.Value = 0;
                window.DialY.Value = 0;
                window.AimChosen = true;
            };

            // An aimed mortar shows its aim straight away
            _window.AimChosen = mortar.HasTarget;
        }
    }

    // #Cythisiax Added - the server sends the bare map when the window opens, an empty path hides it
    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_window == null || state is not MortarMapBuiState map)
            return;

        if (string.IsNullOrEmpty(map.TexturePath))
        {
            _window.MapPanel.Visible = false;
            return;
        }

        var texturePath = new ResPath(map.TexturePath);
        var resourceCache = IoCManager.Resolve<IResourceCache>();
        if (!resourceCache.TryGetResource<TextureResource>(new ResPath("/Textures") / texturePath, out var texture))
        {
            _window.MapPanel.Visible = false;
            return;
        }

        var bounds = new Box2(map.BoundsLeft, map.BoundsBottom, map.BoundsRight, map.BoundsTop);
        _window.AimMap.SetTexture(texture.Texture, bounds);
        _window.AimMap.SetRegionMask(texturePath);
        _window.AimMap.SetRegions(map.Regions);
        _window.MapPanel.Visible = true;
    }

    public void Refresh()
    {
        if (_window is not { IsOpen: true })
            return;

        if (!EntMan.TryGetComponent(Owner, out MortarComponent? mortar))
            return;

        static void SetValue(FloatSpinBox spinBox, int value)
        {
            // Leave a box someone is typing in alone when new state arrives.
            if (spinBox.HasKeyboardFocus())
                return;

            spinBox.Value = value;
        }

        SetValue(_window.TargetX, mortar.Target.X);
        SetValue(_window.TargetY, mortar.Target.Y);
        SetValue(_window.DialX, mortar.Dial.X);
        SetValue(_window.DialY, mortar.Dial.Y);
        _window.MaxDialLabel.Text = Loc.GetString("rmc-mortar-offset-max", ("max", mortar.MaxDial));

        // Nothing to watch until an illumination round has landed somewhere.
        _window.CameraButton.Disabled = mortar.ImpactCamera == null;

        // Targets are absolute coordinates, so show where the mortar itself is.
        var position = EntMan.GetComponent<TransformComponent>(Owner).WorldPosition;
        _window.MortarPositionLabel.Text = Loc.GetString("rmc-mortar-position",
            ("x", (int) MathF.Round(position.X)),
            ("y", (int) MathF.Round(position.Y)));
    }
}
