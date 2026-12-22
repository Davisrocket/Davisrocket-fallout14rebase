// #Cythisiax Added - blocks the sentry bot built-in gun when combat mode is off and shows a short popup
using Content.Shared.CombatMode;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Robot.SentryBot.Combat;

/// <summary>
/// Stops the sentry bot built-in gun from firing unless the bot is in combat mode.
/// Runs in Shared so the client predicts the block the same way the server does.
/// </summary>
public sealed partial class SentryBotCombatLockSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SentryBotCombatLockComponent, ShotAttemptedEvent>(OnShotAttempted);
    }

    private void OnShotAttempted(Entity<SentryBotCombatLockComponent> ent, ref ShotAttemptedEvent args)
    {
        if (_combatMode.IsInCombatMode(args.User))
            return;

        args.Cancel();

        // Holding full auto retries every frame, so only show the popup once per cooldown.
        var now = _timing.CurTime;
        if (ent.Comp.LastPopup is { } last && now - last < TimeSpan.FromSeconds(ent.Comp.PopupCooldown))
            return;

        ent.Comp.LastPopup = now;
        _popup.PopupClient(Loc.GetString("sentrybot-combat-lock-popup"), ent.Owner, args.User);
    }
}
