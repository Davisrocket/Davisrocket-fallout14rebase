using Content.Client._ft14.Effects;
using Content.Shared.Explosion.Components;

namespace Content.Client.Explosion;

// #Cythisiax Added - explosions are drawn with live's flame shader, and the fire burns down after the blast
public sealed partial class ExplosionOverlaySystem
{
    private ExplosionFlameOverlay? _flames;

    private void AddFlameOverlay()
    {
        _flames = new ExplosionFlameOverlay(EntityManager, _appearance);
        _overlayMan.AddOverlay(_flames);
    }

    private void RemoveFlameOverlay()
    {
        _overlayMan.RemoveOverlay<ExplosionFlameOverlay>();
        _flames = null;
    }

    private void BurnDown(ExplosionVisualsComponent visuals, ExplosionVisualsTexturesComponent? textures)
    {
        if (textures != null)
            _flames?.AddBurnDown(visuals, textures);
    }
}
