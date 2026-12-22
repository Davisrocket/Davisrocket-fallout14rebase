// #Cythisiax Added - a Sentry Bot that gets repaired back to life stops its death countdown

using Content.Server.Popups;
using Content.Shared._ft14.Robot;
using Content.Shared._ft14.Robot.SentryBot.Overload;
using Content.Shared.Trigger.Components;
using Content.Shared.Trigger.Systems;
using Content.Shared.Mobs;
using Content.Shared.Popups;

namespace Content.Server._ft14.Robot;

/// <summary>
/// Death starts an 8 second fuse on the Sentry Bot. If someone brings it back before the fuse runs out,
/// this pulls the fuse so the repaired bot does not blow up anyway.
/// </summary>
public sealed partial class SentryBotFuseSystem : EntitySystem
{
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private TriggerSystem _trigger = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SentryBotChassisComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    private void OnMobStateChanged(Entity<SentryBotChassisComponent> ent, ref MobStateChangedEvent args)
    {
        // a bot that started its own last stand overload keeps counting down even if repaired
        if (args.NewMobState != MobState.Alive || !HasComp<ActiveTimerTriggerComponent>(ent)
            || HasComp<SentryBotOverloadedComponent>(ent))
            return;

        _trigger.StopTimerTrigger(ent.Owner); // #Cythisiax Edited - Wizden trigger API
        _popup.PopupEntity(Loc.GetString("sentrybot-fuse-cancelled"), ent, PopupType.Medium);
    }
}
