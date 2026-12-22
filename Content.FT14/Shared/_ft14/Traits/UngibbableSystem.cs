// #Cythisiax Added - replaces the fork's early return in DestructibleSystem. Wizden asks systems that want to stop
// gibbing to cancel DestructionAttemptEvent, which GibbingSystem.Gib and DoActsBehavior both go through.
using Content.Shared.Destructible;

namespace Content.Shared._ft14.Traits;

public sealed partial class UngibbableSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<UngibbableComponent, DestructionAttemptEvent>(OnDestruction);
    }

    private void OnDestruction(Entity<UngibbableComponent> ent, ref DestructionAttemptEvent args)
    {
        args.Cancel();
    }
}
