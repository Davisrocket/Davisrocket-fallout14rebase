// #Cythisiax Added - cursor icon while picking who to offer to, ported from the fork
using Content.Shared._ft14.OfferItem;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Client._ft14.OfferItem;

public sealed partial class OfferItemIndicatorSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, OfferItemCVars.ShowIndicator, OnShowChanged, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<OfferItemIndicatorOverlay>();
    }

    private void OnShowChanged(bool show)
    {
        if (show)
            _overlay.AddOverlay(new OfferItemIndicatorOverlay());
        else
            _overlay.RemoveOverlay<OfferItemIndicatorOverlay>();
    }
}
