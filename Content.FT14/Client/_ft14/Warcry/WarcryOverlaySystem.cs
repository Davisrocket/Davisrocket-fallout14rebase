using Robust.Client.Graphics;

namespace Content.Client._ft14.Warcry;

/// <summary>
/// Registers the persistent warcry radius overlay.
/// </summary>
public sealed partial class WarcryOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new WarcryOverlay(EntityManager));
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<WarcryOverlay>();
    }
}