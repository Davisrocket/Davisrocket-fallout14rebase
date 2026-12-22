using Content.Shared.CombatMode.Pacification;

namespace Content.Shared._ft14.PacifismBlocked;

public sealed class PacifismBlockedSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PacifismBlockedComponent, AttemptPacifiedThrowEvent>(OnAttemptPacifiedThrow);
    }

    private void OnAttemptPacifiedThrow(Entity<PacifismBlockedComponent> ent, ref AttemptPacifiedThrowEvent args)
    {
        args.Cancel("pacified-cannot-throw");
    }
}
