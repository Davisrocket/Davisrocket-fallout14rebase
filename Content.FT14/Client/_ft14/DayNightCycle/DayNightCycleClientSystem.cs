// #Cythisiax Added - ported from fork Content.Client/_Misfits/DayNightCycle/DayNightCycleClientSystem.cs
// The colour is no longer written here: Wizden LightCycleClientSystem drives MapLight and Content.FT14 DayNightCycleSystem
// supplies the keyed colour. This system only answers "where is the cycle right now" for the sun shadow overlay,
// using the same time base as LightCycle so the sun and the light agree.
using Content.Shared._ft14.DayNightCycle;
using Content.Shared.GameTicking;
using Content.Shared.Light.Components;
using Robust.Shared.Timing;

namespace Content.Client._ft14.DayNightCycle;

public sealed partial class DayNightCycleClientSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private MetaDataSystem _metadata = default!;

    /// <summary>
    /// Gets the cycle position (0-1, 0 = dawn at round start) for a map with a day/night cycle.
    /// False when the map has no <see cref="DayNightCycleComponent"/> or <see cref="LightCycleComponent"/>.
    /// </summary>
    public bool TryGetCycleTime(EntityUid mapUid, out float time)
    {
        time = 0f;
        // #Cythisiax Edited - fall back to DayNightCycleComponent timing if LightCycleComponent has not arrived yet
        if (!TryComp<DayNightCycleComponent>(mapUid, out var dayNight))
            return false;

        var pausedTime = _metadata.GetPauseTime(mapUid);

        if (TryComp<LightCycleComponent>(mapUid, out var cycle))
        {
            var durationSeconds = (float) cycle.Duration.TotalSeconds;
            if (durationSeconds > 0f)
            {
                var seconds = (float) _timing.CurTime
                    .Add(cycle.Offset)
                    .Subtract(_ticker.RoundStartTimeSpan)
                    .Subtract(pausedTime)
                    .TotalSeconds;

                time = (MathF.Max(0f, seconds) % durationSeconds) / durationSeconds;
                return true;
            }
        }

        var fallbackDuration = dayNight.CycleDurationMinutes * 60f;
        if (fallbackDuration <= 0f)
            return false;

        var fallbackOffset = TimeSpan.FromSeconds(dayNight.StartOffset * fallbackDuration);
        var fallbackSeconds = (float) _timing.CurTime
            .Add(fallbackOffset)
            .Subtract(_ticker.RoundStartTimeSpan)
            .Subtract(pausedTime)
            .TotalSeconds;

        time = (MathF.Max(0f, fallbackSeconds) % fallbackDuration) / fallbackDuration;
        return true;
    }
}
