// #Cythisiax Added - drives Wizden LightCycle from DayNightCycleComponent (fork 240 min cycle, start offset, no random offset).
// Replaces the fork DayNightCycleRoundStartSyncSystem: LightCycle already measures from GameTicker.RoundStartTimeSpan,
// so every round starts at cycle time 0 (dawn) without a separate round-start stamp.
using Content.Shared._ft14.DayNightCycle;
using Content.Shared.Light.Components;

namespace Content.Server._ft14.DayNightCycle;

public sealed class DayNightCycleLightCycleSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<DayNightCycleComponent, ComponentStartup>(OnStartup);
    }

    private void OnStartup(Entity<DayNightCycleComponent> ent, ref ComponentStartup args)
    {
        var durationSeconds = ent.Comp.CycleDurationMinutes * 60f;

        var cycle = EnsureComp<LightCycleComponent>(ent);
        cycle.Duration = TimeSpan.FromSeconds(durationSeconds);
        // dawn at round start, no random phase
        cycle.InitialOffset = false;
        cycle.Offset = TimeSpan.FromSeconds(ent.Comp.StartOffset * durationSeconds);
        cycle.Enabled = true;
        Dirty(ent.Owner, cycle);
    }
}
