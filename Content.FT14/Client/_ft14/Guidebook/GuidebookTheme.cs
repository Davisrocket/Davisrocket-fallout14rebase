using Content.Client._ft14.UI;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;

namespace Content.Client._ft14.Guidebook;

public static class GuidebookTheme
{
    // #Cythisiax Changed - guidebook colors now come live from the shared theme by meaning, names kept so callers keep working
    public static Color TitleColor => UiTheme.Heading;
    public static Color SectionColor => UiTheme.Accent;
    public static Color SubSectionColor => UiTheme.AccentDim;
    public static Color BodyTextColor => UiTheme.Text;
    public static Color MutedTextColor => UiTheme.TextDim;
    public static Color LinkColor => UiTheme.Info;
    public static Color LinkHoverColor => Color.InterpolateBetween(UiTheme.Info, Color.White, 0.35f);
    public static Color DividerColor => UiTheme.Border;
    public static Color InfoBackground => UiTheme.PanelSunken;
    public static Color InfoBorder => UiTheme.Info;
    public static Color WarningBackground => UiTheme.BadBg;
    public static Color WarningBorder => UiTheme.Warn;
    public static Color ExampleBackground => UiTheme.PanelSunken;
    public static Color ExampleBorder => UiTheme.BorderStrong;
    public static Color CodeBackground => UiTheme.PanelWell;
    public static Color CodeBorder => UiTheme.TextDim;
    public static Color CodeTextColor => UiTheme.Text;

    public const string InlineAccentHex = "#caa468";
    public const string DefaultListBullet = "•";
    public const string DefaultLinkText = "View Full Wiki Page";

    public const float TitleBottomMargin = 10f;
    public const float SectionTitleBottomMargin = 8f;
    public const float SubSectionTitleBottomMargin = 6f;
    public const float SubtitleBottomMargin = 6f;
    public const float ParagraphBottomMargin = 10f;
    public const float SectionBottomMargin = 18f;
    public const float SubSectionBottomMargin = 12f;
    public const float ComponentBottomMargin = 12f;
    public const float DividerTopMargin = 2f;
    public const float DividerBottomMargin = 12f;
    public const float DividerThickness = 2f;
    public const float ListIndent = 16f;
    public const float ListItemBottomMargin = 4f;
    public const float BreakHeight = 8f;
    public const float AccentBarWidth = 4f;
    public const float CalloutPadding = 10f;

    public static readonly Thickness PagePadding = new(14, 12, 14, 18);

    public static StyleBoxFlat CreatePanel(Color background, Color border, float borderWidth = 1f)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = background,
            BorderColor = border,
            BorderThickness = new Thickness(borderWidth),
        };
    }

    public static StyleBoxFlat CreateSolidPanel(Color background)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = background,
        };
    }

    public static void ApplyPageTitle(Label label)
    {
        label.StyleClasses.Add("LabelHeadingBigger");
        label.FontColorOverride = TitleColor;
        label.HorizontalExpand = true;
        label.Margin = new Thickness(0, 0, 0, TitleBottomMargin);
    }

    public static void ApplySectionTitle(Label label)
    {
        label.StyleClasses.Add("LabelHeading");
        label.FontColorOverride = SectionColor;
        label.HorizontalExpand = true;
        label.Margin = new Thickness(0, 0, 0, SectionTitleBottomMargin);
    }

    public static void ApplySubSectionTitle(Label label)
    {
        label.StyleClasses.Add("LabelSubText");
        label.FontColorOverride = SubSectionColor;
        label.HorizontalExpand = true;
        label.Margin = new Thickness(0, 0, 0, SubSectionTitleBottomMargin);
    }

    public static void ApplyMutedLabel(Label label, float bottomMargin = 0f)
    {
        label.FontColorOverride = MutedTextColor;
        label.HorizontalExpand = true;
        label.Margin = new Thickness(0, 0, 0, bottomMargin);
    }

    public static void ApplyBodyLabel(RichTextLabel label, float bottomMargin = ParagraphBottomMargin)
    {
        label.HorizontalExpand = true;
        label.Margin = new Thickness(0, 0, 0, bottomMargin);
    }
}