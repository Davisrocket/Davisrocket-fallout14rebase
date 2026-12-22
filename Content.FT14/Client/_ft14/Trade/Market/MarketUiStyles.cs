// #Cythisiax Add - Shared visual language for the Wendover market terminal.
using System.Linq;
using Content.Client._ft14.UI;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using static Robust.Client.UserInterface.StylesheetHelpers;

namespace Content.Client._ft14.Trade.Market;

public static class MarketUiStyles
{
    public const string Panel = "MarketPanel";

    // #Cythisiax Changed - colors now read the live theme each time, never stored
    private static Color Green => UiTheme.Accent;
    private static Color DimGreen => UiTheme.BorderStrong;
    private static Color DarkGreen => UiTheme.Border;
    private static Color Background => UiTheme.Background;
    private static Color PanelBackground => UiTheme.PanelRaised;

    public static Stylesheet Create()
    {
        var baseRules = IoCManager.Resolve<IStylesheetManager>().SheetNanotrasen.Rules;
        return new Stylesheet(baseRules.Concat(CreateRules()).ToList());
    }

    public static void ApplyActionButton(Button button)
    {
        button.StyleBoxOverride = Box(PanelBackground, Green, new Thickness(2));
        button.MinHeight = System.Math.Max(button.MinHeight, 28);
        button.ModulateSelfOverride = Green;
    }

    private static StyleRule[] CreateRules()
    {
        return
        [
            Element<PanelContainer>()
                .Class(Panel)
                .Prop(PanelContainer.StylePropertyPanel, Box(PanelBackground, DarkGreen, new Thickness(1))),

            Element<PanelContainer>()
                .Class(DefaultWindow.StyleClassWindowPanel)
                .Prop(PanelContainer.StylePropertyPanel, Box(Background, DimGreen, new Thickness(2))),

            Element<PanelContainer>()
                .Class(DefaultWindow.StyleClassWindowHeader)
                .Prop(PanelContainer.StylePropertyPanel, Box(DarkGreen, DimGreen, new Thickness(0, 0, 0, 2))),

            Element<Label>()
                .Class(DefaultWindow.StyleClassWindowTitle)
                .Prop(Label.StylePropertyFontColor, Green),
        ];
    }

    private static StyleBoxFlat Box(Color background, Color border, Thickness thickness)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = background,
            BorderColor = border,
            BorderThickness = thickness,
        };
    }
}
