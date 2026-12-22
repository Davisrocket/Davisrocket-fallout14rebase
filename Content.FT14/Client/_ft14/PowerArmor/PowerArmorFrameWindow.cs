// #Cythisiax Added - The parts window of a power armour frame: the frame in the middle, its six slots around it with
// each part's health, and the fusion core and dock button below. Click a slot to fit or remove a part.
using System.Numerics;
using Content.Client._ft14.UI;
using Content.Client.UserInterface.Controls;
using Content.Shared._ft14.PowerArmor.Frame;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._ft14.PowerArmor;

public sealed class PowerArmorFrameWindow : FancyWindow
{
    // The character faces the viewer, so its right side is on the left of the window.
    private static readonly PowerArmorPartSlot[] LeftSlots =
        { PowerArmorPartSlot.Helmet, PowerArmorPartSlot.RightArm, PowerArmorPartSlot.RightLeg };

    private static readonly PowerArmorPartSlot[] RightSlots =
        { PowerArmorPartSlot.Torso, PowerArmorPartSlot.LeftArm, PowerArmorPartSlot.LeftLeg };

    public event Action<PowerArmorPartSlot>? SlotPressed;
    public event Action? CorePressed;
    public event Action? DockPressed;

    private readonly Dictionary<PowerArmorPartSlot, Card> _cards = new();
    private readonly Card _core;
    private readonly SpriteView _frame;
    private readonly Label _status;
    private readonly Button _dock;

    public PowerArmorFrameWindow()
    {
        Title = Loc.GetString("pa-frame-window-title");
        MinSize = new Vector2(620, 440);

        _frame = new SpriteView
        {
            Scale = new Vector2(4, 4),
            OverrideDirection = Direction.South,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        };

        _core = new Card(Loc.GetString("pa-frame-window-core")) { HorizontalExpand = true };
        _core.OnPressed += _ => CorePressed?.Invoke();

        _status = new Label { HorizontalExpand = true, ClipText = true, FontColorOverride = UiTheme.TextDim };
        _dock = new Button { MinWidth = 140 };
        _dock.OnPressed += _ => DockPressed?.Invoke();

        ContentsContainer.AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            Margin = new Thickness(8),
            Children =
            {
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    SeparationOverride = 8,
                    VerticalExpand = true,
                    Children =
                    {
                        Column(LeftSlots),
                        new PanelContainer
                        {
                            PanelOverride = UiTheme.Sunken(),
                            MinWidth = 210,
                            HorizontalExpand = true,
                            Children = { _frame },
                        },
                        Column(RightSlots),
                    },
                },
                _core,
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    SeparationOverride = 8,
                    Children = { _status, _dock },
                },
            },
        });
    }

    private BoxContainer Column(PowerArmorPartSlot[] slots)
    {
        var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        foreach (var slot in slots)
        {
            var card = new Card(Loc.GetString(SlotName(slot))) { MinWidth = 190, VerticalExpand = true };
            card.OnPressed += _ => SlotPressed?.Invoke(slot);
            _cards[slot] = card;
            box.AddChild(card);
        }

        return box;
    }

    public void SetFrame(EntityUid frame)
    {
        _frame.SetEntity(frame);
    }

    public void ShowState(PowerArmorFrameUiState state, IEntityManager entities, HashSet<PowerArmorPartSlot> held, bool isPilot)
    {
        var docked = state is { Docked: true, Piloted: false };

        foreach (var slot in state.Slots)
        {
            if (!_cards.TryGetValue(slot.Slot, out var card))
                continue;

            // The helmet comes off anywhere, also for the pilot from inside.
            var canChange = slot.Slot == PowerArmorPartSlot.Helmet ? !state.Piloted || isPilot : docked;

            if (slot.Part is not { } part)
            {
                var fits = canChange && held.Contains(slot.Slot);
                card.SetEmpty(Loc.GetString("pa-frame-window-empty"), fits ? Loc.GetString("pa-frame-window-fit") : string.Empty, fits);
                card.Disabled = !canChange;
                continue;
            }

            var fraction = slot.MaxIntegrity > 0 ? (float) slot.Integrity / slot.MaxIntegrity : 0f;
            card.SetFilled(entities.GetEntity(part), slot.Name, slot.Broken ? 0f : fraction,
                slot.Broken
                    ? Loc.GetString("pa-frame-window-broken")
                    : Loc.GetString("pa-frame-window-integrity", ("current", slot.Integrity), ("max", slot.MaxIntegrity)),
                canChange ? Loc.GetString("pa-frame-window-remove") : null);
            card.Disabled = !canChange;
        }

        if (state.Core is { } core)
        {
            _core.SetFilled(entities.GetEntity(core), string.Empty, state.CoreCharge,
                Loc.GetString("pa-frame-window-core-charge", ("percent", (int) MathF.Round(state.CoreCharge * 100f))),
                state.Piloted ? null : Loc.GetString("pa-frame-window-remove"));
        }
        else
        {
            _core.SetEmpty(Loc.GetString("pa-frame-window-empty"),
                state.Piloted ? string.Empty : Loc.GetString("pa-frame-window-core-insert"), false);
        }

        _core.Disabled = state.Piloted;
        _core.Visible = !state.Coreless || state.Core != null;

        _dock.Text = Loc.GetString(state.Docked ? "pa-frame-window-undock" : "pa-frame-window-dock");
        _dock.Disabled = state.Piloted;
        _status.Text = Loc.GetString(state.Piloted ? "pa-frame-window-status-piloted"
            : state.Docked ? "pa-frame-window-status-docked"
            : "pa-frame-window-status-undocked");
    }

    private static string SlotName(PowerArmorPartSlot slot)
    {
        return slot switch
        {
            PowerArmorPartSlot.Helmet => "pa-frame-slot-helmet",
            PowerArmorPartSlot.Torso => "pa-frame-slot-torso",
            PowerArmorPartSlot.LeftArm => "pa-frame-slot-arm-left",
            PowerArmorPartSlot.RightArm => "pa-frame-slot-arm-right",
            PowerArmorPartSlot.LeftLeg => "pa-frame-slot-leg-left",
            _ => "pa-frame-slot-leg-right",
        };
    }

    /// <summary>A clickable box with a picture, a title, a bar and a line under it.</summary>
    private sealed class Card : ContainerButton
    {
        private readonly SpriteView _icon;
        private readonly Label _value;
        private readonly ProgressBar _bar;

        public Card(string title)
        {
            StyleBoxOverride = UiTheme.Raised();
            _icon = new SpriteView
            {
                Scale = new Vector2(1.5f, 1.5f),
                SetSize = new Vector2(48, 48),
                OverrideDirection = Direction.South,
                VerticalAlignment = VAlignment.Center,
            };
            _value = new Label { ClipText = true, FontColorOverride = UiTheme.TextDim };
            _bar = new ProgressBar { MinValue = 0f, MaxValue = 1f, MinHeight = 8, HorizontalExpand = true };

            AddChild(new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                SeparationOverride = 6,
                Margin = new Thickness(6),
                Children =
                {
                    _icon,
                    new BoxContainer
                    {
                        Orientation = BoxContainer.LayoutOrientation.Vertical,
                        HorizontalExpand = true,
                        VerticalAlignment = VAlignment.Center,
                        SeparationOverride = 3,
                        Children =
                        {
                            new Label { Text = Capital(title), FontColorOverride = UiTheme.Heading },
                            _bar,
                            _value,
                        },
                    },
                },
            });
        }

        public void SetEmpty(string text, string hint, bool highlight)
        {
            _icon.SetEntity((EntityUid?) null);
            _bar.Visible = false;
            _value.Text = hint.Length > 0 ? hint : text;
            _value.FontColorOverride = highlight ? UiTheme.Good : UiTheme.TextDim;
            ToolTip = null;
            StyleBoxOverride = highlight ? UiTheme.Tinted(UiTheme.Good) : UiTheme.Sunken();
        }

        public void SetFilled(EntityUid item, string name, float fraction, string value, string? hint)
        {
            _icon.SetEntity(item.IsValid() ? item : null);
            var color = fraction > 0.66f ? UiTheme.Good : fraction > 0.33f ? UiTheme.Warn : UiTheme.Bad;
            _bar.Visible = true;
            _bar.Value = fraction;
            _bar.ForegroundStyleBoxOverride = UiTheme.Flat(color, color, 0);
            _value.Text = value;
            _value.FontColorOverride = color;
            ToolTip = name.Length > 0 && hint != null ? $"{name}\n{hint}" : name.Length > 0 ? name : hint;
            StyleBoxOverride = UiTheme.Raised();
        }

        private static string Capital(string text)
        {
            // joining a single char to a string compiles into a call the client sandbox refuses, and the client won't start
            return text.Length == 0 ? text : text[..1].ToUpperInvariant() + text[1..];
        }
    }
}
