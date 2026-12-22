// #Cythisiax Added - client side for the Sentry Bot threat scan, keeps the list of marked mobs and runs the overlay

using Content.Shared._ft14.Robot.SentryBot.Scan;
using Robust.Client.Graphics;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Robot.SentryBot.Scan;

public sealed partial class SentryBotThreatScanSystem : EntitySystem // #Cythisiax Fixed - partial so the [Dependency] fields compile under the analyzers
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private SentryBotThreatScanOverlay? _overlay;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<SentryBotThreatScanPulseEvent>(OnPulse);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        RemoveOverlay();
    }

    private void OnPulse(SentryBotThreatScanPulseEvent ev)
    {
        // a new pulse replaces whatever was showing
        RemoveOverlay();

        _overlay = new SentryBotThreatScanOverlay(
            EntityManager,
            _timing,
            _transform,
            ev.Origin,
            ev.Contacts,
            ev.Seconds,
            ev.Range);
        _overlayManager.AddOverlay(_overlay);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_overlay != null && _overlay.Expired)
            RemoveOverlay();
    }

    private void RemoveOverlay()
    {
        if (_overlay == null)
            return;

        _overlayManager.RemoveOverlay(_overlay);
        _overlay = null;
    }
}
