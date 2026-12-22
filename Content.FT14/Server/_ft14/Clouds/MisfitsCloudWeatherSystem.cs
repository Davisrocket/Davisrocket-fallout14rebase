// #Cythisiax Added - ported from fork Content.Server/_Misfits/Clouds/MisfitsCloudWeatherSystem.cs.
// Weather prestaging system: starts cloud cover ahead of rain/storm events and lets it linger after weather ends
// via the natural FadeOut phase. Only affects map entities with NCCloudLayerComponent.WeatherLinkEnabled = true.
// Wizden weather is now a status effect on the map entity (WeatherStatusEffectComponent) instead of WeatherComponent,
// so "weather is running" is read from the status effect end time through the public StatusEffectsSystem API.
using Content.Shared._ft14.Clouds;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weather;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Clouds;

/// <summary>
/// Polls maps that have an <see cref="NCCloudLayerComponent"/> (with <c>WeatherLinkEnabled = true</c>).
/// When a weather status effect is on the map and not yet shutting down, the cloud layer is force-started so
/// clouds build BEFORE rain arrives. When weather ends (or starts its shutdown) the clouds are stopped normally,
/// letting them linger through their FadeOutSeconds before auto-scheduling resumes.
///
/// Only clouds this system triggered are stopped: auto-scheduled or manually-triggered clouds are never interrupted.
/// </summary>
public sealed partial class MisfitsCloudWeatherSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private NCCloudLayerSystem _cloudLayer = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    // Throttle: poll once per second rather than every tick.
    private float _accumulator;
    private const float Interval = 1f;

    /// <summary>Map entities whose cloud layer was started by this system.</summary>
    private readonly HashSet<EntityUid> _weatherTriggered = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCCloudLayerComponent, ComponentShutdown>(OnCloudShutdown);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _weatherTriggered.Clear();
    }

    private void OnCloudShutdown(EntityUid uid, NCCloudLayerComponent component, ref ComponentShutdown args)
    {
        _weatherTriggered.Remove(uid);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += frameTime;
        if (_accumulator < Interval)
            return;
        _accumulator -= Interval;

        var query = EntityQueryEnumerator<NCCloudLayerComponent>();
        while (query.MoveNext(out var uid, out var clouds))
        {
            if (!clouds.WeatherLinkEnabled)
                continue;

            var weatherActive = IsWeatherRunning(uid);

            if (weatherActive)
            {
                // Weather is active: start clouds if they are idle and we haven't
                // started them yet (avoids double-triggering auto-running clouds).
                if (!_weatherTriggered.Contains(uid)
                    && (clouds.Phase == NCCloudLayerPhase.Inactive
                        || clouds.Phase == NCCloudLayerPhase.FadingOut))
                {
                    // null duration = indefinite; we control stop via weather end.
                    _cloudLayer.ForceStartClouds(uid, clouds, null);
                    _weatherTriggered.Add(uid);
                }
            }
            else
            {
                // Weather gone: only stop what WE started.
                if (!_weatherTriggered.Contains(uid))
                    continue;

                if (clouds.Phase == NCCloudLayerPhase.FadingIn
                    || clouds.Phase == NCCloudLayerPhase.Active)
                {
                    // ForceStopClouds clears ManualOverride and begins FadeOut;
                    // after fade-out completes the base system calls ScheduleNextAutomatic.
                    _cloudLayer.ForceStopClouds(uid, clouds);
                }

                _weatherTriggered.Remove(uid);
            }
        }
    }

    /// <summary>
    /// True if the map has at least one weather status effect that is not already in its shutdown window.
    /// The old Starting/Running states map to "more than ShutdownTime left" (or no end time at all).
    /// </summary>
    private bool IsWeatherRunning(EntityUid map)
    {
        if (!_statusEffects.TryGetEffectsEndTimeWithComp<WeatherStatusEffectComponent>(map, out var endTime))
            return false;

        // null end time = a weather that never ends
        if (endTime == null)
            return true;

        return endTime.Value - _timing.CurTime > SharedWeatherSystem.ShutdownTime;
    }
}
