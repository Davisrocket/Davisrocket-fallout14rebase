// #Cythisiax Added - moved out of Wizden's ParallaxControl.cs unchanged
using System.Numerics;
using Content.Client.Parallax.Data;
using Content.Client.Parallax.Managers;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.ViewVariables;

namespace Content.Client.Parallax;

public sealed partial class ParallaxControl
{
    // #Cythisiax Added - draws the current Fallout 14 menu background frame scaled to cover the control
    private bool DrawFrames(DrawingHandleScreen handle)
    {
        var tex = _menuFrames.GetFrame();
        if (tex == null)
            return false;

        var ourSize = PixelSize;
        var texSize = tex.Size;
        var scale = MathF.Max((float) ourSize.X / texSize.X, (float) ourSize.Y / texSize.Y);
        var drawSize = new Vector2(texSize.X * scale, texSize.Y * scale);
        var origin = (ourSize - drawSize) / 2f;

        handle.DrawTextureRect(tex, UIBox2.FromDimensions(origin, drawSize));
        return true;
    }
}
