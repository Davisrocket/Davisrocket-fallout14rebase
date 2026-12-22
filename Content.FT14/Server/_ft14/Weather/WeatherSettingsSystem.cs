// #Cythisiax Added - runs the fork-only weather settings (WeatherSettingsComponent) that Wizden's weather does not have:
// the start-of-weather announcement, radioactive weather, and the random weather roll for the main map.
// Ported from the fork's edits to Content.Server/Weather/WeatherSystem.cs (EE WeatherPrototype fields), now on status effects.
using System.Linq;
using Content.Server._ft14.ZLevels.Weather;
using Content.Server.Chat.Systems;
using Content.Server.GameTicking;
using Content.Server.Maps;
using Content.Server.Radiation.Components;
using Content.Server.Radiation.Systems;
using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared._ft14.Weather;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Ghost.Components; // #Cythisiax Fixed - Wizden moved GhostComponent here
using Content.Shared.Light.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Weather;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player; // #Cythisiax Fixed - Filter lives here
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Weather;

public sealed partial class WeatherSettingsSystem : EntitySystem
{
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameMapManager _gameMapManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private RadiationSystem _radiation = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedWeatherSystem _weather = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ServerGameTicker _gameTicker = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<RoofComponent> _roofQuery = default!;

    private const float EffectInterval = 1f;

    // 30 to 60 minutes between random weathers, 5 to 10 minutes long, radioactive ones are shorter (1 to 3)
    private static readonly TimeSpan RandomMinDelay = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RandomMaxDelay = TimeSpan.FromMinutes(60);
    private static readonly TimeSpan RandomMinDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RandomMaxDuration = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RandomRadioactiveMinDuration = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RandomRadioactiveMaxDuration = TimeSpan.FromMinutes(3);

    private float _effectTimer;
    private TimeSpan? _nextRandomWeather;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<WeatherSettingsComponent, StatusEffectAppliedEvent>(OnWeatherApplied);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _nextRandomWeather = null;
        _effectTimer = 0f;
    }

    private void OnWeatherApplied(Entity<WeatherSettingsComponent> ent, ref StatusEffectAppliedEvent args)
    {
        var settings = ent.Comp;
        if (!settings.ShowMessage || settings.Message == string.Empty || !HasComp<WeatherStatusEffectComponent>(ent))
            return;

        var mapUid = args.Target;

        // additional floors mirror the ground weather, only the ground map tells the players about it
        if (HasComp<CMUZLevelWeatherComponent>(mapUid))
            return;

        var sender = settings.Sender != null
            ? Loc.GetString(settings.Sender.Value)
            : Loc.GetString("weather-announcement");
        var color = settings.Radioactive ? Color.Red : Color.LightSkyBlue;
        var message = Loc.GetString(settings.Message);

        // maps with their own weather list only tell the players standing on that map
        if (HasComp<MapWeatherPoolComponent>(mapUid) && TryComp<MapComponent>(mapUid, out var mapComp))
        {
            _chat.DispatchFilteredAnnouncement(Filter.BroadcastMap(mapComp.MapId),
                message,
                sender: sender,
                playSound: false,
                colorOverride: color);
        }
        else
        {
            _chat.DispatchGlobalAnnouncement(message, sender, colorOverride: color);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _effectTimer += frameTime;
        if (_effectTimer >= EffectInterval)
        {
            var elapsed = _effectTimer;
            _effectTimer = 0f;
            RunRadioactiveWeather(elapsed);
        }

        UpdateRandomWeather();
    }

    private void RunRadioactiveWeather(float elapsed)
    {
        var weathers = EntityQueryEnumerator<WeatherStatusEffectComponent, StatusEffectComponent, WeatherSettingsComponent>();
        while (weathers.MoveNext(out var weatherUid, out _, out var status, out var settings))
        {
            // only once the weather is fully in, like the fork's Running state
            if (!settings.Radioactive ||
                status.AppliedTo is not { } mapUid ||
                _weather.GetWeatherPercent((weatherUid, status)) < 1f)
            {
                continue;
            }

            var query = EntityQueryEnumerator<RadiationReceiverComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out _, out var xform))
            {
                if (HasComp<GhostComponent>(uid) || HasComp<WeatherImmuneComponent>(uid))
                    continue;

                if (!IsWeatherExposed(mapUid, xform))
                    continue;

                _radiation.IrradiateEntity(uid, settings.RadsPerSecond, elapsed);
            }
        }
    }

    private bool IsWeatherExposed(EntityUid mapUid, TransformComponent xform)
    {
        if (xform.MapUid != mapUid || xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return false;

        _roofQuery.TryComp(gridUid, out var roof);
        var tile = _map.GetTileRef((gridUid, grid), xform.Coordinates);
        return _weather.CanWeatherAffect((gridUid, grid, roof), tile);
    }

    #region Random weather

    private void UpdateRandomWeather()
    {
        if (!_config.GetCVar(CCVars.AutoWeather) || _gameTicker.RunLevel != GameRunLevel.InRound)
        {
            _nextRandomWeather = null;
            return;
        }

        if (WeatherEventRunning())
        {
            _nextRandomWeather = null;
            return;
        }

        if (_nextRandomWeather == null)
        {
            var delay = _random.NextFloat((float) RandomMinDelay.TotalSeconds, (float) RandomMaxDelay.TotalSeconds);
            _nextRandomWeather = _timing.CurTime + TimeSpan.FromSeconds(delay);
            return;
        }

        if (_timing.CurTime < _nextRandomWeather.Value)
            return;

        _nextRandomWeather = null;

        if (RandomWeather() is not { } weatherId || GetMainMap() is not { } mapId)
            return;

        var radioactive = false;
        var maxLength = (float?) null;
        if (_proto.TryIndex(weatherId, out var weatherProto) &&
            weatherProto.TryComp(out WeatherSettingsComponent? settings, _compFactory))
        {
            radioactive = settings.Radioactive;
            maxLength = settings.Duration;
        }

        var min = radioactive ? RandomRadioactiveMinDuration : RandomMinDuration;
        var max = radioactive ? RandomRadioactiveMaxDuration : RandomMaxDuration;
        var length = _random.NextFloat((float) min.TotalSeconds, (float) max.TotalSeconds);
        if (maxLength is > 0f)
            length = MathF.Min(length, maxLength.Value);

        _weather.TrySetWeather(mapId, weatherId, out _, TimeSpan.FromSeconds(length));
        Log.Info($"Randomizing weather to {weatherId} on map {mapId}");
    }

    /// <summary>
    /// Any weather on a map without its own weather list holds the random roll back, maps with a pool roll on their own.
    /// </summary>
    private bool WeatherEventRunning()
    {
        var query = EntityQueryEnumerator<WeatherStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out _, out _, out var status))
        {
            if (status.AppliedTo is not { } mapUid || HasComp<MapWeatherPoolComponent>(mapUid))
                continue;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Try to guess the main map the weather should fall on, the lowest running map that has no weather list of its own
    /// and is not an extra floor following another map's weather.
    /// </summary>
    private MapId? GetMainMap()
    {
        MapId? best = null;
        var query = EntityQueryEnumerator<MapComponent>();
        while (query.MoveNext(out var uid, out var map))
        {
            if (map.MapId == MapId.Nullspace ||
                map.MapPaused ||
                !map.MapInitialized ||
                HasComp<MapWeatherPoolComponent>(uid) ||
                HasComp<CMUZLevelWeatherComponent>(uid))
            {
                continue;
            }

            if (best == null || map.MapId.GetHashCode() < best.Value.GetHashCode())
                best = map.MapId;
        }

        return best;
    }

    private bool CanRollOnCurrentMap(WeatherSettingsComponent settings)
    {
        if (settings.AllowedMaps.Count == 0)
            return true;

        var mapId = _gameMapManager.GetSelectedMap()?.ID;
        return mapId != null && settings.AllowedMaps.Contains(mapId);
    }

    private EntProtoId? RandomWeather()
    {
        var candidates = new List<(EntProtoId Id, int Chance)>();
        var total = 0;
        foreach (var proto in _proto.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.Abstract ||
                !proto.TryComp(out WeatherSettingsComponent? settings, _compFactory) ||
                !proto.TryComp(out WeatherStatusEffectComponent? _, _compFactory) ||
                settings.Chance <= 0 ||
                !CanRollOnCurrentMap(settings))
            {
                continue;
            }

            candidates.Add((proto.ID, settings.Chance));
            total += settings.Chance;
        }

        if (total <= 0)
            return null;

        var roll = _random.Next(total);
        foreach (var (id, chance) in candidates)
        {
            if (roll < chance)
                return id;

            roll -= chance;
        }

        return null;
    }

    #endregion
}
