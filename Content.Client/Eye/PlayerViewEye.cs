// #Cythisiax Added - shared "is this viewport the player's own view" check for screen overlays.
// The F14 z-level viewport renders through its own eye, so a plain `Viewport.Eye == playerEye` test
// made damage/blind/flash/drunk/drug overlays never draw. The F14 client sets ExtraCheck.
using System;
using Robust.Shared.Graphics;

namespace Content.Client.Eye;

public static class PlayerViewEye
{
    public static Func<IEye?, IEye, bool>? ExtraCheck;

    public static bool Is(IEye? viewportEye, IEye? playerEye)
    {
        if (viewportEye == playerEye)
            return true;

        return playerEye != null && (ExtraCheck?.Invoke(viewportEye, playerEye) ?? false);
    }
}
