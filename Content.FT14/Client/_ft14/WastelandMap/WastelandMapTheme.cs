// #Cythisiax Added - ported from fork Content.Client/_Misfits/UI UiTheme usage, which Wizden does not have.
// Plain colours for the wasteland map window and the Overwatch roster. Same look as HolotapeTheme.

using Robust.Client.Graphics;
using Robust.Shared.Maths;

namespace Content.Client._ft14.WastelandMap;

/// <summary>
/// Fixed colours and panel boxes for the wasteland map and Overwatch windows. Stands in for the fork's UiTheme.
/// </summary>
internal static class WastelandMapTheme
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
