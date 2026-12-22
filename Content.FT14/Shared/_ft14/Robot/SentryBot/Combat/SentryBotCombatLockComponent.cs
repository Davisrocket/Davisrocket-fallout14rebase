// #Cythisiax Added - keeps the sentry bot built-in gun from firing unless combat mode is on
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Robot.SentryBot.Combat;

/// <summary>
/// Put this on a sentry bot so its built-in gun only fires while combat mode is on.
/// Clicks made with combat mode off are blocked and a short popup tells the player why.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SentryBotCombatLockComponent : Component
{
    /// <summary>
    /// Seconds to wait between popups, so holding full auto does not spam the message.
    /// </summary>
    [DataField]
    public float PopupCooldown = 1.5f;

    /// <summary>
    /// When the last popup was shown, null if none has been shown yet.
    /// </summary>
    [ViewVariables]
    public TimeSpan? LastPopup;
}
