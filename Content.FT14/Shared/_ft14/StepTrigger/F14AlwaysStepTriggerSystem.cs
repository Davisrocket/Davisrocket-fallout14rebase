using Content.Shared.StepTrigger.Systems;

namespace Content.Shared._ft14.StepTrigger;

public sealed partial class F14AlwaysStepTriggerSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<F14AlwaysStepTriggerComponent, StepTriggerAttemptEvent>(OnStepTriggerAttempt);
    }

    private void OnStepTriggerAttempt(Entity<F14AlwaysStepTriggerComponent> ent, ref StepTriggerAttemptEvent args)
    {
        args.Continue = true;
    }
}
