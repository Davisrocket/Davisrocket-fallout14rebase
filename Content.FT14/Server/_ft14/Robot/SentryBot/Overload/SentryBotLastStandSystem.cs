// #Cythisiax Added - handles the last stand overload action for the player sentry bot

using Content.Shared.Trigger.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared._ft14.Robot.SentryBot.Overload;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Explosion.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;

namespace Content.Server._ft14.Robot.SentryBot.Overload;

/// <summary>
/// Lets a hurt sentry bot start its own core countdown. It reuses the normal death fuse, so the lights
/// flash and the same blast goes off. The bot also gets faster so it can charge at the enemy.
/// </summary>
public sealed partial class SentryBotLastStandSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TriggerSystem _trigger = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SentryBotLastStandComponent, MapInitEvent>(OnMapInit); // #Cythisiax Fixed - actions on MapInit (engine 299 logs an error otherwise)
        SubscribeLocalEvent<SentryBotLastStandComponent, SentryBotLastStandEvent>(OnLastStand);
        SubscribeLocalEvent<SentryBotOverloadedComponent, ComponentShutdown>(OnOverloadedShutdown);
    }

    private void OnMapInit(EntityUid uid, SentryBotLastStandComponent comp, MapInitEvent args)
    {
        _actions.AddAction(uid, ref comp.ActionEntity, comp.ActionId);
    }

    private void OnLastStand(EntityUid uid, SentryBotLastStandComponent comp, SentryBotLastStandEvent args)
    {
        if (args.Handled)
            return;

        // Already counting down, nothing to do
        if (HasComp<SentryBotOverloadedComponent>(uid) || HasComp<Content.Shared.Trigger.Components.ActiveTimerTriggerComponent>(uid))
            return;

        // A wrecked bot cannot start anything
        if (!_mobState.IsAlive(uid))
            return;

        if (!TryComp<DamageableComponent>(uid, out var damageable)
            || !TryComp<MobThresholdsComponent>(uid, out var thresholds)
            || !_thresholds.TryGetDeadThreshold(uid, out var dead, thresholds))
            return;

        // Too healthy, refuse and keep the action ready
        if (_damageable.GetTotalDamage((uid, damageable)) < dead.Value * comp.DamageFraction)
        {
            args.Handled = true;
            _popup.PopupEntity(Loc.GetString("sentrybot-laststand-too-healthy"), uid, uid, PopupType.Medium);
            return;
        }

        args.Handled = true;

        // Mark first so the fuse system never cancels this one
        EnsureComp<SentryBotOverloadedComponent>(uid);
        _speed.RefreshMovementSpeedModifiers(uid);

        // Same timer the death blast uses, this also makes the lights flash and the bot call out
        _trigger.ActivateTimerTrigger(uid, uid); // #Cythisiax Edited - Wizden trigger API

        _popup.PopupEntity(Loc.GetString("sentrybot-laststand-warning"), uid, PopupType.LargeCaution);
    }

    private void OnOverloadedShutdown(EntityUid uid, SentryBotOverloadedComponent comp, ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(uid))
            _speed.RefreshMovementSpeedModifiers(uid);
    }
}
