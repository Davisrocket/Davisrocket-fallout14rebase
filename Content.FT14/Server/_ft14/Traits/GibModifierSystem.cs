// #Cythisiax Edited - ported from fork Content.Server/_Misfits/Traits/GibModifierSystem.cs onto Wizden's Destructible and
// nubody. There are no per-limb thresholds to scale: only the entity's own thresholds that end in a GibBehavior change.
using Content.Server.Destructible;
using Content.Server.Destructible.Thresholds.Behaviors;
using Content.Shared._ft14.Traits;
using Content.Shared.Destructible.Thresholds.Triggers;

namespace Content.Server._ft14.Traits;

public sealed partial class GibModifierSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GibModifierComponent, ComponentInit>(OnComponentInit);
    }

    private void OnComponentInit(Entity<GibModifierComponent> ent, ref ComponentInit args)
    {
        if (ent.Comp.Ungibbable)
            EnsureComp<UngibbableComponent>(ent);
        else
            RemComp<UngibbableComponent>(ent);

        if (MathF.Abs(ent.Comp.GibThresholdMultiplier - 1f) < 0.001f
            || !TryComp(ent, out DestructibleComponent? destructible))
            return;

        foreach (var threshold in destructible.Thresholds)
        {
            if (!threshold.Behaviors.Exists(behavior => behavior is GibBehavior))
                continue;

            switch (threshold.Trigger)
            {
                case DamageTypeTrigger typeTrigger:
                    typeTrigger.Damage = typeTrigger.Damage * ent.Comp.GibThresholdMultiplier;
                    break;
                case DamageTrigger totalTrigger:
                    totalTrigger.Damage = totalTrigger.Damage * ent.Comp.GibThresholdMultiplier;
                    break;
            }
        }
    }
}
