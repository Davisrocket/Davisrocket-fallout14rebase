// #Cythisiax Added - ported from the fork's TraitStatModifierSystem (crit and dead modifiers only). Runs on the server:
// MobThresholds replicate, so the client sees the new numbers by state.
using Content.Shared._ft14.Traits;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;

namespace Content.Server._ft14.Traits;

public sealed partial class TraitThresholdModifierSystem : EntitySystem
{
    [Dependency] private MobThresholdSystem _threshold = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CritModifierComponent, ComponentStartup>(OnCritStartup);
        SubscribeLocalEvent<DeadModifierComponent, ComponentStartup>(OnDeadStartup);
    }

    private void OnCritStartup(Entity<CritModifierComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<MobThresholdsComponent>(ent, out var thresholds))
            return;

        var crit = _threshold.GetThresholdForState(ent, MobState.Critical, thresholds);
        if (crit != 0)
            _threshold.SetMobStateThreshold(ent, crit + ent.Comp.CritThresholdModifier, MobState.Critical, thresholds);
    }

    private void OnDeadStartup(Entity<DeadModifierComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<MobThresholdsComponent>(ent, out var thresholds))
            return;

        var dead = _threshold.GetThresholdForState(ent, MobState.Dead, thresholds);
        if (dead != 0)
            _threshold.SetMobStateThreshold(ent, dead + ent.Comp.DeadThresholdModifier, MobState.Dead, thresholds);
    }
}
