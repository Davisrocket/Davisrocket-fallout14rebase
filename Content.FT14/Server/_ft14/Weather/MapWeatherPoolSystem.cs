// #Cythisiax Added - rolls weather for maps that have their own weather list, like the Glowing Sea.
// Ported onto Wizden's weather status effects (SharedWeatherSystem.TrySetWeather) from the EE WeatherComponent.
using Content.Server.GameTicking;
using Content.Shared._ft14.Weather;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weather;
using Robust.Shared.Configuration;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Weather;

/// <summary>
/// Every map with its own weather list gets its own timer. When the timer runs out it picks a weather
/// off the list and starts it. Paused maps, like a side map nobody is on, just wait.
/// </summary>
public sealed partial class MapWeatherPoolSystem : EntitySystem
{
    // #Cythisiax Fixed - the prototype TryGetComponent without a factory is obsolete, TryComp takes the factory
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private ServerGameTicker _gameTicker = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedWeatherSystem _weather = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_config.GetCVar(CCVars.AutoWeather) || _gameTicker.RunLevel != GameRunLevel.InRound)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MapWeatherPoolComponent, MapComponent>();
        while (query.MoveNext(out var uid, out var pool, out var map))
        {
            // something is already falling here, wait for it to finish first
            if (HasWeatherRunning(uid))
            {
                pool.NextRoll = null;
                continue;
            }

            if (pool.NextRoll == null)
            {
                pool.NextRoll = now + Minutes(pool.MinDelay, pool.MaxDelay);
                continue;
            }

            if (now < pool.NextRoll.Value)
                continue;

            pool.NextRoll = null;
            if (PickWeather(pool) is not { } weatherId)
                continue;

            var length = Minutes(pool.MinDuration, pool.MaxDuration);
            if (_proto.TryIndex<EntityPrototype>(weatherId, out var weatherProto) &&
                weatherProto.TryComp<WeatherSettingsComponent>(out var settings, _compFactory) &&
                settings.Duration is { } duration &&
                duration > 0f &&
                duration < length.TotalSeconds)
            {
                length = TimeSpan.FromSeconds(duration);
            }

            // TrySetWeather replaces whatever is running on the map, which is what the pool wants.
            _weather.TrySetWeather(map.MapId, weatherId, out _, length);
            Log.Info($"Map {map.MapId} rolled its own weather {weatherId}");
        }
    }

    /// <summary>
    /// Any weather status effect on the map counts as running, the pool waits for it to end.
    /// </summary>
    private bool HasWeatherRunning(EntityUid uid)
    {
        return _statusEffects.TryEffectsWithComp<WeatherStatusEffectComponent>(uid, out var effects) &&
               effects.Count > 0;
    }

    private EntProtoId? PickWeather(MapWeatherPoolComponent pool)
    {
        var total = 0;
        foreach (var (_, weight) in pool.Weather)
            total += Math.Max(weight, 0);

        if (total <= 0)
            return null;

        var roll = _random.Next(total);
        foreach (var (id, weight) in pool.Weather)
        {
            if (weight <= 0)
                continue;

            if (roll < weight)
                return id;

            roll -= weight;
        }

        return null;
    }

    private TimeSpan Minutes(float min, float max)
    {
        return TimeSpan.FromMinutes(_random.NextFloat(min, MathF.Max(min, max)));
    }
}
