// #Cythisiax Added - "stretch viewport to fit" fills the window's full height, without borders above and below.
using Content.Shared.CCVar;

namespace Content.Client.UserInterface.Controls;

public sealed partial class MainViewport
{
    /// <summary>
    /// A whole number scale, but only if it covers the window. With "prefer integer scaling" on, borders are the
    /// player's own choice.
    /// </summary>
    private int? CalcBorderlessSnap()
    {
        if (CalcSnappingFactor() is not { } factor)
            return null;

        if (_cfg.GetCVar(CCVars.ViewportSnapToleranceMargin) > 0)
            return factor;

        var scaled = Viewport.ViewportSize * factor;
        return scaled.X >= PixelSize.X && scaled.Y >= PixelSize.Y ? factor : null;
    }
}
