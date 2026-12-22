// #Misfits Add - Server-definable UI color palette prototype, drives the swappable stylesheet theme.
// #Cythisiax Changed - added the full unified theme tokens with bench defaults, so old yml still loads, and swapped the xml summaries for plain comments
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.UI;

// A selectable UI color palette. Servers can ship their own and the client stores the chosen id in the
// ui.theme_palette CVar then rebuilds the Nano stylesheet from the resolved prototype.
// If the saved id is not on a server the client falls back to its built in default colors.
[Prototype("misfitsUiTheme")]
public sealed partial class UiThemePrototype : IPrototype, IComparable<UiThemePrototype>
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    // Fluent localization id shown in the options dropdown
    [DataField("name", required: true)]
    public string Name { get; private set; } = string.Empty;

    // Sort order within the dropdown, low to high
    [DataField]
    public int Order;

    // Main accent for headings, dividers and borders
    [DataField] public Color Accent = Color.FromHex("#e0b84a");

    // Softer accent for secondary things
    [DataField] public Color AccentDim = Color.FromHex("#b8943a");

    // Themed panel fill
    [DataField] public Color PanelBg = Color.FromHex("#0d1813");

    [DataField] public Color ButtonDefault = Color.FromHex("#163E1E");
    [DataField] public Color ButtonHovered = Color.FromHex("#205A2C");
    [DataField] public Color ButtonPressed = Color.FromHex("#2E7D3F");
    [DataField] public Color ButtonDisabled = Color.FromHex("#10240F");

    // #Cythisiax Added - unified theme tokens, defaults are the faction research bench look
    // Window root fill and deepest panel
    [DataField] public Color Background = Color.FromHex("#0a120e");

    // Normal panels, headers and title bar
    [DataField] public Color PanelRaised = Color.FromHex("#0d1813");

    // Inset wells, line edit fill and graphs
    [DataField] public Color PanelWell = Color.FromHex("#07100b");

    // Idle or locked boxes and inactive rows
    [DataField] public Color PanelSunken = Color.FromHex("#0e1712");

    // Every panel border and separator
    [DataField] public Color Border = Color.FromHex("#1f3a2a");

    // Stronger border and scrollbar hover
    [DataField] public Color BorderStrong = Color.FromHex("#2b4434");

    // Body text
    [DataField] public Color Text = Color.FromHex("#b8f5c8");

    // Titles and headings
    [DataField] public Color Heading = Color.FromHex("#e7ffee");

    // Hints, subtext and placeholders
    [DataField] public Color TextDim = Color.FromHex("#4f7a60");

    // Disabled text
    [DataField] public Color TextDisabled = Color.FromHex("#2f4a3a");

    // Positive state and success
    [DataField] public Color Good = Color.FromHex("#6ff0a0");

    // Softer positive and available
    [DataField] public Color Ok = Color.FromHex("#5fd38a");

    // Error, danger and alert
    [DataField] public Color Bad = Color.FromHex("#e06a4a");

    // Neutral info and links
    [DataField] public Color Info = Color.FromHex("#7fb6ff");

    // Warning and in progress
    [DataField] public Color Warn = Color.FromHex("#e0b84a");

    // Panel tint behind accent things and selection fill
    [DataField] public Color AccentBg = Color.FromHex("#2a2410");

    // Finished or good fill
    [DataField] public Color GoodBg = Color.FromHex("#1f6b3a");

    // Danger fill
    [DataField] public Color BadBg = Color.FromHex("#2a1410");

    public int CompareTo(UiThemePrototype? other)
    {
        return Order.CompareTo(other?.Order);
    }
}
