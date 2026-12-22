// #Cythisiax Added - one icon that fails to draw used to take the whole HUD behind it down
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client._ft14.UserInterface;

/// <summary>
/// Sprite view for HUD slots. The engine stops drawing the interface when a control throws, so an icon that fails
/// is skipped for a while and named in the log instead of blanking the HUD every frame.
/// </summary>
public sealed class GuardedSpriteView : SpriteView
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IGameTiming _timing;
    private readonly ISawmill _sawmill;

    private EntityUid? _failed;
    private TimeSpan _retryAt;

    public GuardedSpriteView()
    {
        _timing = IoCManager.Resolve<IGameTiming>();
        _sawmill = IoCManager.Resolve<ILogManager>().GetSawmill("ui.icon");
    }

    protected override void Draw(IRenderHandle renderHandle)
    {
        EntityUid? shown = Entity?.Owner;
        if (_failed != null && _failed == shown && _timing.RealTime < _retryAt)
            return;

        try
        {
            base.Draw(renderHandle);
            _failed = null;
        }
        catch (Exception e)
        {
            _failed = shown;
            _retryAt = _timing.RealTime + RetryDelay;
            _sawmill.Error($"Could not draw the icon of {EntMan.ToPrettyString(shown)}: {e}");
        }
    }
}
