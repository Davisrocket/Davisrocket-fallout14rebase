// #Cythisiax Added - ported from fork (no fork counterpart; staged copy kept)
// #Cythisiax Added - the Yes or No window shown before a Capture or before placing a flag
using System.Numerics;
using Content.Client.Eui;
using Content.Shared._ft14.Territory;
using Content.Shared.Eui;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Territory;

public sealed class TerritoryCaptureConfirmEui : BaseEui
{
    private readonly DefaultWindow _window;
    private readonly RichTextLabel _text;
    private bool _answered;

    public TerritoryCaptureConfirmEui()
    {
        _window = new DefaultWindow
        {
            MinSize = new Vector2(400, 150),
        };

        // the server sends which words to show, see HandleState
        _text = new RichTextLabel();
        var text = _text;

        var yes = new Button { Text = Loc.GetString("territory-capture-confirm-yes"), HorizontalExpand = true };
        var no = new Button { Text = Loc.GetString("territory-capture-confirm-no"), HorizontalExpand = true };

        var buttons = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
        buttons.AddChild(yes);
        buttons.AddChild(no);

        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(6),
            SeparationOverride = 10,
        };
        box.AddChild(text);
        box.AddChild(buttons);
        _window.Contents.AddChild(box);

        yes.OnPressed += _ => Answer(true);
        no.OnPressed += _ => Answer(false);
        _window.OnClose += () => Answer(false);
    }

    private void Answer(bool accept)
    {
        if (_answered)
            return;

        _answered = true;
        SendMessage(new TerritoryCaptureConfirmMessage(accept));
        _window.Close();
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is not TerritoryCaptureConfirmState confirm)
            return;

        _window.Title = Loc.GetString(confirm.Title);
        _text.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString(confirm.Text)));
    }

    public override void Opened()
    {
        _window.OpenCentered();
    }

    public override void Closed()
    {
        _answered = true;
        _window.Close();
    }
}
