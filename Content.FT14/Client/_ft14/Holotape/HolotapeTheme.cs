// #Cythisiax Added - replaces the fork's UiTheme for the holotape window, which is not live in Wizden.
// Plain green-on-black colours matching the terminal look.

using Robust.Client.Graphics;
using Robust.Shared.Graphics;
using Robust.Shared.Maths;

namespace Content.Client._ft14.Holotape;

/// <summary>
/// Fixed colours for the holotape/terminal viewer. Stands in for the fork's UiTheme.
/// </summary>
internal static class HolotapeTheme
{
    public static readonly Color Heading = Color.FromHex("#33FF33");
    public static readonly Color Text = Color.FromHex("#33FF33");
    public static readonly Color TextDim = Color.FromHex("#1a5c1a");
    public static readonly Color Border = Color.FromHex("#1a5c1a");
    public static readonly Color PanelRaised = Color.FromHex("#0d2a0d");
    public static readonly Color PanelSunken = Color.FromHex("#081108");

    public static StyleBoxFlat Panel() => new() { BackgroundColor = Color.Black };

    public static StyleBoxFlat Sunken() => new() { BackgroundColor = PanelSunken };

    public static StyleBoxFlat Divider() => new() { BackgroundColor = Border };
}
