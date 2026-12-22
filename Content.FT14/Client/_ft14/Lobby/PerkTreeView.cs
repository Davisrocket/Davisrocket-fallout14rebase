// #Cythisiax Added - perk and pet trees of the character editor, ported from the fork's TalentTreeView / TalentTreeNode.
// One column per category; each perk is a button in tier order, with a line up to the perk it needs.
using System.Numerics;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Lobby;

public sealed record PerkBranch(string Title, IReadOnlyList<PerkEntry> Perks);

public sealed record PerkEntry(string Id, string Name, int Points, int Tier, string? PrerequisiteId);

/// <summary>What a perk button shows: picked, whether its requirements fail, and the tooltip markup.</summary>
public readonly record struct PerkState(bool Owned, bool Unusable, string Tooltip);

public sealed class PerkTreeNode : Button
{
    public readonly PerkEntry Perk;

    private static readonly Color OwnedColor = new(0.55f, 0.9f, 0.6f);
    private static readonly Color BrokenColor = new(1f, 0.5f, 0.45f);
    private static readonly Color LockedColor = Color.Gray.WithAlpha(0.55f);

    private string _tooltipMarkup = string.Empty;

    public PerkTreeNode(PerkEntry perk)
    {
        Perk = perk;
        ToggleMode = true;
        HorizontalExpand = true;
        Margin = new Thickness(0, 2);

        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            Children =
            {
                new Label
                {
                    Text = perk.Tier > 0 ? perk.Tier.ToString() : string.Empty,
                    StyleClasses = { StyleClass.LabelSubText },
                    SetWidth = 24,
                    VerticalAlignment = VAlignment.Center,
                },
                new Label
                {
                    Text = perk.Name,
                    VerticalAlignment = VAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0),
                },
                new Label
                {
                    Text = perk.Points > 0 ? $"+{perk.Points}" : perk.Points.ToString(),
                    StyleClasses = { StyleClass.LabelSubText },
                    HorizontalAlignment = HAlignment.Right,
                    HorizontalExpand = true,
                    VerticalAlignment = VAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0),
                },
            },
        });

        // Descriptions and requirement reasons carry [color] markup, which a plain ToolTip string would show raw.
        TooltipSupplier = _ =>
        {
            var tooltip = new Tooltip { MaxWidth = 500 };
            tooltip.SetMessage(FormattedMessage.FromMarkupPermissive(_tooltipMarkup));
            return tooltip;
        };
    }

    public void SetState(PerkState state)
    {
        Pressed = state.Owned;
        // A picked perk that stopped qualifying stays clickable, so it can be taken off.
        Disabled = state.Unusable && !state.Owned;
        _tooltipMarkup = state.Tooltip;

        if (state.Owned)
            Modulate = state.Unusable ? BrokenColor : OwnedColor;
        else
            Modulate = state.Unusable ? LockedColor : Color.White;
    }
}

public sealed class PerkTreeView : Control
{
    private static readonly Color EdgeOwned = Color.FromHex("#7fb06b");
    private static readonly Color EdgeLocked = Color.FromHex("#555555");

    private readonly Dictionary<string, PerkTreeNode> _nodes = new();

    /// <summary>A perk button was clicked; the bool is whether it should now be picked.</summary>
    public event Action<string, bool>? PerkToggled;

    public void SetBranches(IReadOnlyList<PerkBranch> branches)
    {
        RemoveAllChildren();
        _nodes.Clear();

        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        AddChild(root);

        foreach (var branch in branches)
        {
            var column = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                MinWidth = 230,
                Margin = new Thickness(0, 0, 16, 0),
            };
            column.AddChild(new Label
            {
                Text = branch.Title,
                StyleClasses = { StyleClass.LabelHeading },
                Margin = new Thickness(0, 0, 0, 6),
            });

            foreach (var perk in branch.Perks)
            {
                var node = new PerkTreeNode(perk);
                node.OnToggled += args => PerkToggled?.Invoke(perk.Id, args.Pressed);
                _nodes[perk.Id] = node;
                column.AddChild(node);
            }

            root.AddChild(column);
        }
    }

    public void UpdateStates(Func<string, PerkState> getState)
    {
        foreach (var (id, node) in _nodes)
        {
            node.SetState(getState(id));
        }
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        foreach (var child in _nodes.Values)
        {
            if (child.Perk.PrerequisiteId is not { } needed || !_nodes.TryGetValue(needed, out var parent))
                continue;

            // Drawing works in physical pixels, so the pixel positions keep the lines on the buttons at any UI scale.
            var origin = GlobalPixelPosition;
            var from = parent.GlobalPixelPosition - origin + new Vector2(parent.PixelWidth / 2f, parent.PixelHeight);
            var to = child.GlobalPixelPosition - origin + new Vector2(child.PixelWidth / 2f, 0f);
            handle.DrawLine(from, to, parent.Pressed ? EdgeOwned : EdgeLocked);
        }
    }
}
