// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Client/ZLevels/Core/CMUViewportEyeExtensions.cs @ 6b9050983c; see ATTRIBUTION.md
using Content.Client.Viewport;
using Robust.Shared.Graphics;

namespace Content.Client._ft14.ZLevels.Core;

public static class CMUViewportEyeExtensions
{
    /// <summary>
    /// The player's own view: their eye, or the final <see cref="ScalingViewport.ZEye"/> pass derived from it.
    /// </summary>
    public static bool IsPlayerView(this IEye? viewportEye, IEye playerEye)
    {
        return ReferenceEquals(viewportEye, playerEye) ||
               (viewportEye is ScalingViewport.ZEye { IsFinalPass: true } zEye && ReferenceEquals(zEye.SourceEye, playerEye));
    }
}
