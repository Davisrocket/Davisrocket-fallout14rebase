// #Cythisiax Added - "stretch viewport to fit" fills the whole window, without black borders.
using System.Numerics;
using Content.Client.Viewport;
using Content.Shared.CCVar;

namespace Content.Client.UserInterface.Controls;

public sealed partial class MainViewport
{
    /// <summary>
    /// The side of the view that may go past the edge of the window, so that the other side fills it exactly.
    /// </summary>
    private ScalingViewportIgnoreDimension FillDimension()
    {
        var size = (Vector2) Viewport.ViewportSize;
        if (size.X <= 0 || size.Y <= 0)
            return ScalingViewportIgnoreDimension.None;

        var ratio = PixelSize / size;
        return ratio.X > ratio.Y
            ? ScalingViewportIgnoreDimension.Vertical
            : ScalingViewportIgnoreDimension.Horizontal;
    }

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
