// #Cythisiax Added - ported from fork Content.Client/_Misfits/Territory/TerritoryCaptureOverlaySystem.cs
// #Cythisiax Added - turns on the banner capture circle and bar
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;

namespace Content.Client._ft14.Territory;

public sealed partial class TerritoryCaptureOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IResourceCache _cache = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new TerritoryCaptureOverlay(EntityManager, _eye, _cache));
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay<TerritoryCaptureOverlay>();
    }
}
