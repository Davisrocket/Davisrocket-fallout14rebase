// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Client/ZLevels/Core/CMUZViewportRenderState.cs @ 6b9050983c; see ATTRIBUTION.md
using Robust.Client.Graphics;
using Robust.Shared.Graphics;

namespace Content.Client._ft14.ZLevels.Core;

/// <summary>
/// Restores the caller's viewport state after a composed render, including failed passes.
/// </summary>
internal readonly struct CMUZViewportRenderState : IDisposable
{
    private readonly IClydeViewport _viewport;
    private readonly IEye? _eye;
    private readonly Color? _clearColor;

    public CMUZViewportRenderState(IClydeViewport viewport)
    {
        _viewport = viewport;
        _eye = viewport.Eye;
        _clearColor = viewport.ClearColor;
    }

    public void Dispose()
    {
        _viewport.Eye = _eye;
        _viewport.ClearColor = _clearColor;
    }
}
