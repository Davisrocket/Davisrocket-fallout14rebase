// #Cythisiax Added - blocks the Sentry Bot gun while it is overheated or venting
// Runs on both sides so the client predicts the lockout and does not stutter.

using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._ft14.Robot.SentryBot.Heat;

public sealed partial class SentryBotHeatSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SentryBotHeatComponent, AttemptShootEvent>(OnAttemptShoot);
    }

    private void OnAttemptShoot(Entity<SentryBotHeatComponent> ent, ref AttemptShootEvent args)
    {
        if (!ent.Comp.Overheated && !ent.Comp.Venting)
            return;

        args.Cancelled = true;
    }
}
