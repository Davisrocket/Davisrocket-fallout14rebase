// #Cythisiax Added - client side of the robot picker popup, only uses stock engine UI so it stays inside the client sandbox
using System.Linq;
using System.Numerics;
using Content.Client.Eui;
using Content.Shared._ft14.RobotSlots;
using Content.Shared.Eui;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._ft14.RobotSlots;

/// <summary>
/// The robot picker. Shows before a faction robot spawns, they click a body, type or roll a name, then hit join.
/// </summary>
public sealed partial class RobotSlotPickerEui : BaseEui
{
    private readonly DefaultWindow _window;
    private readonly GridContainer _grid;
    private readonly LineEdit _nameEdit;
    private readonly Button _randomButton;
    private readonly Button _joinButton;
    private readonly Label _nameNote;

    private List<RobotSlotPickerEntry> _entries = new();
    private int? _selected;

    // True once they typed their own name, so picking another body or a refresh doesn't wipe it
    private bool _typedOwnName;

    public RobotSlotPickerEui()
    {
        _grid = new GridContainer
        {
            Columns = 4,
            HorizontalExpand = true,
        };

        var hint = new Label
        {
            Text = Loc.GetString("robot-slot-picker-hint"),
            HorizontalAlignment = Control.HAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6),
        };

        _nameEdit = new LineEdit
        {
            HorizontalExpand = true,
            PlaceHolder = Loc.GetString("robot-slot-picker-name-placeholder"),
        };
        _nameEdit.OnTextChanged += _ => _typedOwnName = true;

        _randomButton = new Button
        {
            Text = Loc.GetString("robot-slot-picker-random-name"),
            Margin = new Thickness(4, 0, 0, 0),
        };
        _randomButton.OnPressed += _ =>
        {
            if (_selected is not { } index)
                return;

            _typedOwnName = false;
            SendMessage(new RobotSlotRerollNameMessage(index));
        };

        var nameRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            Margin = new Thickness(0, 6, 0, 0),
        };
        nameRow.AddChild(new Label
        {
            Text = Loc.GetString("robot-slot-picker-name"),
            Margin = new Thickness(0, 0, 6, 0),
        });
        nameRow.AddChild(_nameEdit);
        nameRow.AddChild(_randomButton);

        _nameNote = new Label
        {
            Text = Loc.GetString("robot-slot-picker-callsign"),
            Visible = false,
            Margin = new Thickness(0, 4, 0, 0),
        };

        _joinButton = new Button
        {
            Text = Loc.GetString("robot-slot-picker-join"),
            HorizontalAlignment = Control.HAlignment.Right,
            Margin = new Thickness(0, 6, 0, 0),
            Disabled = true,
        };
        _joinButton.OnPressed += _ =>
        {
            if (_selected is not { } index)
                return;

            SendMessage(new RobotSlotPickMessage(index, _nameEdit.Text));
        };

        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(6),
        };
        box.AddChild(hint);
        box.AddChild(new ScrollContainer
        {
            HScrollEnabled = false,
            VerticalExpand = true,
            MinSize = new Vector2(0, 320),
            Children = { _grid },
        });
        box.AddChild(nameRow);
        box.AddChild(_nameNote);
        box.AddChild(_joinButton);

        _window = new DefaultWindow
        {
            Title = Loc.GetString("robot-slot-picker-title"),
            MinSize = new Vector2(560, 500),
        };
        _window.Contents.AddChild(box);
        _window.OnClose += () => SendMessage(new CloseEuiMessage());
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is not RobotSlotPickerEuiState cast)
            return;

        _window.Title = cast.Title;
        _entries = cast.Entries;

        // Keep what they had picked if it is still there, otherwise start on the first body
        if (_selected is not { } current || _entries.All(e => e.Index != current))
            _selected = _entries.Count > 0 ? _entries[0].Index : null;

        _grid.RemoveAllChildren();
        var group = new ButtonGroup();
        foreach (var entry in _entries)
            _grid.AddChild(BuildTile(entry, group));

        RefreshName();
    }

    private void Select(int index)
    {
        _selected = index;
        RefreshName();
    }

    // Shows the picked body's name, unless they typed their own
    private void RefreshName()
    {
        var entry = _entries.FirstOrDefault(e => e.Index == _selected);
        _joinButton.Disabled = entry == null;

        var canName = entry?.CanName ?? false;
        _nameEdit.Editable = canName;
        _randomButton.Disabled = !canName;
        _nameNote.Visible = entry != null && !canName;

        if (entry == null || !canName)
        {
            _nameEdit.Text = string.Empty;
            return;
        }

        if (!_typedOwnName)
            _nameEdit.Text = entry.SuggestedName;
    }

    private Control BuildTile(RobotSlotPickerEntry entry, ButtonGroup group)
    {
        var icon = new EntityPrototypeView
        {
            Scale = new Vector2(2, 2),
            MinSize = new Vector2(64, 64),
            HorizontalAlignment = Control.HAlignment.Center,
        };
        if (entry.PreviewPrototype != null)
            icon.SetPrototype(entry.PreviewPrototype);

        var label = new Label
        {
            Text = entry.Label,
            HorizontalAlignment = Control.HAlignment.Center,
            ClipText = true,
        };

        var inner = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
        };
        inner.AddChild(icon);
        inner.AddChild(label);

        var button = new Button
        {
            MinSize = new Vector2(128, 100),
            Margin = new Thickness(2),
            ToolTip = entry.Label,
            ToggleMode = true,
            Group = group,
            Pressed = entry.Index == _selected,
        };
        button.AddChild(inner);

        var index = entry.Index;
        button.OnPressed += _ => Select(index);
        return button;
    }

    public override void Opened()
    {
        base.Opened();
        _window.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();
        _window.Close();
        _window.Dispose();
    }
}
