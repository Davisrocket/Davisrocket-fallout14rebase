// #Cythisiax Added - shared helper so every window reads the live theme colors and makes flat boxes the same way
// Colors are fixed palette values here (fork StyleNano default theme)
using Robust.Client.Graphics;
using Robust.Shared.Maths;

namespace Content.Client._ft14.UI;

public static class UiTheme
{
    // #Cythisiax Edited - the fork's live StyleNano palette is not on Wizden; these are the fork's default values
    private static readonly Color ButtonColorDefault = Color.FromHex("#163E1E");
    private static readonly Color ButtonColorDisabled = Color.FromHex("#10240F");
    private static readonly Color ButtonColorHovered = Color.FromHex("#205A2C");
    private static readonly Color ButtonColorPressed = Color.FromHex("#2E7D3F");
    private static readonly Color NanoGold = Color.FromHex("#e0b84a");
    private static readonly Color PipBoyGreenDim = Color.FromHex("#b8943a");
    private static readonly Color ThemeBackground = Color.FromHex("#0a120e");
    private static readonly Color ThemePanelRaised = Color.FromHex("#0d1813");
    private static readonly Color ThemePanelWell = Color.FromHex("#07100b");
    private static readonly Color ThemePanelSunken = Color.FromHex("#0e1712");
    private static readonly Color ThemeBorder = Color.FromHex("#1f3a2a");
    private static readonly Color ThemeBorderStrong = Color.FromHex("#2b4434");
    private static readonly Color ThemeText = Color.FromHex("#b8f5c8");
    private static readonly Color ThemeHeading = Color.FromHex("#e7ffee");
    private static readonly Color ThemeTextDim = Color.FromHex("#4f7a60");
    private static readonly Color ThemeTextDisabled = Color.FromHex("#2f4a3a");
    private static readonly Color ThemeGood = Color.FromHex("#6ff0a0");
    private static readonly Color ThemeOk = Color.FromHex("#5fd38a");
    private static readonly Color ThemeBad = Color.FromHex("#e06a4a");
    private static readonly Color ThemeInfo = Color.FromHex("#7fb6ff");
    private static readonly Color ThemeWarn = Color.FromHex("#e0b84a");
    private static readonly Color ThemeAccentBg = Color.FromHex("#2a2410");
    private static readonly Color ThemeGoodBg = Color.FromHex("#1f6b3a");
    private static readonly Color ThemeBadBg = Color.FromHex("#2a1410");

    // Style class names, names only so const is fine here
    public const string ClassPanel = "ThemePanel";
    public const string ClassRaised = "ThemeRaised";
    public const string ClassWell = "ThemeWell";
    public const string ClassSunken = "ThemeSunken";
    public const string ClassDivider = "ThemeDivider";
    public const string ClassText = "ThemeText";
    public const string ClassHeading = "ThemeHeading";
    public const string ClassTextDim = "ThemeTextDim";
    public const string ClassGood = "ThemeGood";
    public const string ClassBad = "ThemeBad";
    public const string ClassWarn = "ThemeWarn";
    public const string ClassInfo = "ThemeInfo";
    public const string ClassAccent = "ThemeAccent";

    // Palette colors
    public static Color Background => ThemeBackground;
    public static Color PanelRaised => ThemePanelRaised;
    public static Color PanelWell => ThemePanelWell;
    public static Color PanelSunken => ThemePanelSunken;
    public static Color Border => ThemeBorder;
    public static Color BorderStrong => ThemeBorderStrong;
    public static Color Text => ThemeText;
    public static Color Heading => ThemeHeading;
    public static Color TextDim => ThemeTextDim;
    public static Color TextDisabled => ThemeTextDisabled;
    public static Color Good => ThemeGood;
    public static Color Ok => ThemeOk;
    public static Color Bad => ThemeBad;
    public static Color Info => ThemeInfo;
    public static Color Warn => ThemeWarn;
    public static Color AccentBg => ThemeAccentBg;
    public static Color GoodBg => ThemeGoodBg;
    public static Color BadBg => ThemeBadBg;

    public static Color Accent => NanoGold;
    public static Color AccentDim => PipBoyGreenDim;
    public static Color ButtonDefault => ButtonColorDefault;
    public static Color ButtonHovered => ButtonColorHovered;
    public static Color ButtonPressed => ButtonColorPressed;
    public static Color ButtonDisabled => ButtonColorDisabled;

    // Basic flat box, a new one every call so callers can change it freely
    public static StyleBoxFlat Flat(Color bg, Color border, float thickness = 1)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = bg,
            BorderColor = border,
            BorderThickness = new Thickness(thickness),
        };
    }

    // Window root look
    public static StyleBoxFlat Panel()
    {
        return Flat(Background, Border);
    }

    // Normal panels and headers
    public static StyleBoxFlat Raised()
    {
        return Flat(PanelRaised, Border);
    }

    // Inset wells and graphs
    public static StyleBoxFlat Well()
    {
        return Flat(PanelWell, Border);
    }

    // Idle or locked boxes
    public static StyleBoxFlat Sunken()
    {
        return Flat(PanelSunken, Border);
    }

    // Sunken box with a border color of your choice
    public static StyleBoxFlat Card(Color border)
    {
        return Flat(PanelSunken, border);
    }

    // Small tag box where the border color matches the text color
    public static StyleBoxFlat Badge(Color color)
    {
        return Flat(PanelRaised, color);
    }

    // Thin line, give the control a MinHeight of 1 or 2
    public static StyleBoxFlat Divider()
    {
        return new StyleBoxFlat
        {
            BackgroundColor = Border,
        };
    }

    // See through fill of the given color with a solid border of that color
    public static StyleBoxFlat Tinted(Color color, float alpha = 0.18f)
    {
        return Flat(color.WithAlpha(alpha), color);
    }
}
