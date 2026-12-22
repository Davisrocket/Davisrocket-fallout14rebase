using Content.Client._ft14.ZLevels.Core;

namespace Content.Client._ft14.Eye;

/// <summary>
/// Lets Wizden's screen overlays (blind, damage, flash, drunk...) recognise the z-level viewport eye as the player's own view.
/// </summary>
public sealed class BlindOverlayZLevelFixSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        Content.Client.Eye.PlayerViewEye.ExtraCheck = static (viewportEye, playerEye) => viewportEye.IsPlayerView(playerEye);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        Content.Client.Eye.PlayerViewEye.ExtraCheck = null;
    }
}
