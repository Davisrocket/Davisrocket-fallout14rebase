using System.Diagnostics.CodeAnalysis;
using Content.Client.UserInterface.RichText;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Input;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Chat;

/// <summary>
/// Clickable [Ghost] / [Info] links appended to chat lines for ghosts and aghosts.
/// Syntax: [adminlink="display text" link="payload"/]. On click, walks up the control tree to the nearest
/// <see cref="ILinkClickHandler"/> (the ChatBox) and forwards the payload string.
/// </summary>
[UsedImplicitly]
public sealed class AdminChatLinkTag : IMarkupTagHandler
{
    public string Name => "adminlink";

    public bool TryCreateControl(MarkupNode node, [NotNullWhen(true)] out Control? control)
    {
        if (!node.Value.TryGetString(out var text)
            || !node.Attributes.TryGetValue("link", out var linkParameter)
            || !linkParameter.TryGetString(out var link))
        {
            control = null;
            return false;
        }

        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterMode.Stop,
            FontColorOverride = Color.SkyBlue,
            DefaultCursorShape = Control.CursorShape.Hand
        };

        label.OnMouseEntered += _ => label.FontColorOverride = Color.LightCyan;
        label.OnMouseExited += _ => label.FontColorOverride = Color.SkyBlue;
        label.OnKeyBindDown += args =>
        {
            if (args.Function != EngineKeyFunctions.UIClick)
                return;

            for (var current = label.Parent; current != null; current = current.Parent)
            {
                if (current is not ILinkClickHandler handler)
                    continue;

                handler.HandleClick(link);
                args.Handle();
                return;
            }
        };

        control = label;
        return true;
    }
}
