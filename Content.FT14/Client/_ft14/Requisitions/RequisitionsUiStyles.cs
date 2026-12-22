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

namespace Content.Client._ft14.Requisitions;

public static class RequisitionsUiStyles
{
    public const string ShopTabs = "N14RequisitionsShopTabs";
    public const string Card = "N14RequisitionsCard";
    public const string SidePanel = "N14RequisitionsSidePanel";

    // #Cythisiax Changed - colors now read the live theme each time, never stored, names kept so callers keep working
    public static Color Green => UiTheme.Accent;
    public static Color TextDim => UiTheme.TextDim;
    public static Color DimGreen => UiTheme.BorderStrong;
    public static Color DarkGreen => UiTheme.Border;
    public static Color Background => UiTheme.Background;
    public static Color PanelBackground => UiTheme.PanelRaised;

    public static Stylesheet Create()
    {
        var baseRules = IoCManager.Resolve<IStylesheetManager>().SheetNanotrasen.Rules;
        return new Stylesheet(baseRules.Concat(CreateRules()).ToList());
    }

    public static StyleBox WindowPanel()
    {
        return new StyleBoxFlat
        {
            BackgroundColor = Background,
            BorderColor = DimGreen,
            BorderThickness = new Thickness(2),
        };
    }

    public static StyleBox CardPanel()
    {
        return new StyleBoxFlat
        {
            BackgroundColor = PanelBackground,
            BorderColor = DarkGreen,
            BorderThickness = new Thickness(1),
            ContentMarginLeftOverride = 4,
            ContentMarginRightOverride = 4,
            ContentMarginTopOverride = 2,
            ContentMarginBottomOverride = 2,
        };
    }

    public static void ApplyQuantityButton(Button button)
    {
        button.StyleBoxOverride = Box(PanelBackground, Green, new Thickness(2));
        button.MinWidth = System.Math.Max(button.MinWidth, 36);
        button.MinHeight = System.Math.Max(button.MinHeight, 30);
        button.ModulateSelfOverride = Green;
    }

    private static StyleRule[] CreateRules()
    {
        var activeTab = Box(UiTheme.AccentBg, Green, new Thickness(2));
        activeTab.SetContentMarginOverride(StyleBox.Margin.Horizontal, 9);
        activeTab.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        var inactiveTab = Box(Background, DimGreen, new Thickness(2));
        inactiveTab.SetContentMarginOverride(StyleBox.Margin.Horizontal, 9);
        inactiveTab.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        var panel = Box(Background, DimGreen, new Thickness(2));

        return
        [
            Element<TabContainer>()
                .Class(ShopTabs)
                .Prop(TabContainer.StylePropertyPanelStyleBox, panel)
                .Prop(TabContainer.StylePropertyTabStyleBox, activeTab)
                .Prop(TabContainer.StylePropertyTabStyleBoxInactive, inactiveTab)
                .Prop(TabContainer.stylePropertyTabFontColor, Green)
                .Prop(TabContainer.StylePropertyTabFontColorInactive, UiTheme.TextDim),

            Element<PanelContainer>()
                .Class(Card)
                .Prop(PanelContainer.StylePropertyPanel, CardPanel()),

            Element<PanelContainer>()
                .Class(SidePanel)
                .Prop(PanelContainer.StylePropertyPanel, WindowPanel()),

            Element<PanelContainer>()
                .Class(DefaultWindow.StyleClassWindowPanel)
                .Prop(PanelContainer.StylePropertyPanel, WindowPanel()),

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
