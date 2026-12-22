// #Cythisiax Added - ported from the fork's SlipperySystem edit (OnSlippableModifierSlipped). The fork changed the slip
// event's ParalyzeTime; Wizden has no such field, so Wizden's SlipAttemptEvent gains DurationMultiplier (see needs-16a).
using Content.Shared.Slippery;

namespace Content.Shared._ft14.Traits;

public sealed partial class SlippableModifierSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SlippableModifierComponent, SlipAttemptEvent>(OnSlipAttempt);
    }

    private void OnSlipAttempt(Entity<SlippableModifierComponent> ent, ref SlipAttemptEvent args) // #Cythisiax Fixed - Entity<T> handlers take the event by ref
    {
        args.DurationMultiplier *= ent.Comp.ParalyzeTimeMultiplier;
    }
}
