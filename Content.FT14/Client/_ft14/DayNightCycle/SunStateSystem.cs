// #Cythisiax Added - ported from fork Content.Client/_Misfits/DayNightCycle/SunStateSystem.cs
// works out where the sun (or moon at night) is for the map the player is looking at
// the sun shadow overlay reads this every frame, strength eases so it never pops when clouds or weather roll in
// Weather is Wizden status-effect weather (WeatherStatusEffectComponent on a map-applied StatusEffectComponent).

using System.Numerics;
using Content.Client.Weather;
using Content.Shared.CCVar;
using Content.Shared._ft14.Clouds;
using Content.Shared._ft14.DayNightCycle; // #Cythisiax Added - DayNightCycleComponent for preview override check
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Weather;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Client._ft14.DayNightCycle;

/// <summary>
/// Snapshot of the sun model for the current frame.
/// </summary>
public readonly struct SunState
{
    /// <summary>False when there is nothing worth drawing (no cycle on the map, night, or fully faded out).</summary>
    public bool Active { get; init; }

    /// <summary>Map this state was worked out for.</summary>
    public MapId Map { get; init; }

    /// <summary>Unit vector in world space pointing toward the sun (x east, y north).</summary>
    public Vector2 SunDir { get; init; }

    /// <summary>Sun height above the horizon in radians.</summary>
    public float Elevation { get; init; }

    /// <summary>Shadow length in tiles per tile of caster height.</summary>
    public float LenPerHeight { get; init; }

    /// <summary>Longest shadow in tiles the shader needs to march.</summary>
    public float MaxReach { get; init; }

    /// <summary>How dark a full shadow is, 0 to 1. Already eased and already reduced by clouds and weather.</summary>
    public float Strength { get; init; }

    public Vector3 ShadowTint { get; init; }
    public Vector3 SunTint { get; init; }

    /// <summary>Penumbra growth per tile of distance.</summary>
    public float Softness { get; init; }
}

/// <summary>
/// Where the sun or moon sits for the sky view. Ignores the shadow toggle, strength and weather.
/// </summary>
public readonly struct SunSkyState
{
    public float CycleTime { get; init; }

    /// <summary>Point on the arc in world space (x east, y north), not normalized.</summary>
    public Vector2 ArcPoint { get; init; }

    /// <summary>Height of the sun or moon above the horizon in radians, 0 when neither is up.</summary>
    public float Elevation { get; init; }

    public bool IsMoon { get; init; }

    /// <summary>False in the short gaps where neither the sun nor the moon is up.</summary>
    public bool IsUp { get; init; }

    /// <summary>1 at high noon, 0 at sunrise and sunset, -1 at midnight.</summary>
    public float SunHeight { get; init; }

    /// <summary>True from midnight to noon.</summary>
    public bool Rising { get; init; }
}

public sealed partial class SunStateSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IConfigurationManager _cfg = default!; // #Cythisiax Added - client sun shadow toggles and preview time
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private DayNightCycleClientSystem _cycle = default!;
    [Dependency] private WeatherSystem _weather = default!;

    // numbers from the shared brief
    private const float SunRise = 0.98f;
    private const float DayLength = 0.70f;
    // #Cythisiax Edited - lower peak angle so midday keeps clear directional shadows on streets and mobs
    private const float MaxSunElevation = 48f * MathF.PI / 180f;
    private const float MoonStart = 0.72f;
    private const float MoonLength = 0.23f;
    private const float MoonPeak = 40f * MathF.PI / 180f;
    private const float MoonStrength = 0.30f; // #Cythisiax Edited - was 0.12, too faint to see
    private const float SunStrength = 0.56f;
    // tallest caster in tiles (walls are 1), a hair extra so the soft tip is not cut off
    private const float MaxHeight = 1.1f;
    private const float MaxShadowReach = 10f;
    // #Cythisiax Added - low sun gets close to this many tiles of shadow per tile of height and never past it
    private const float LongestShadow = 2.5f;
    private const float Softness = 0.12f;
    private const float EaseRate = 3f;

    private static readonly Vector3 White = new(1f, 1f, 1f);
    private static readonly Vector3 GoldenSun = new(1.0f, 0.86f, 0.68f);
    // these multiply the floor in linear light so they look lighter on screen than the numbers say
    private static readonly Vector3 DayShadow = new(0.38f, 0.44f, 0.58f);
    private static readonly Vector3 GoldenShadow = new(0.32f, 0.36f, 0.54f);
    private static readonly Vector3 MoonShadow = new(0.56f, 0.62f, 0.82f);

    private float _strength;
    private MapId _lastMap = MapId.Nullspace;
    private bool _enabled = true;
    private float _strengthScale = 1f;
    private float _timeOverride = -1f;

    /// <summary>
    /// Whether client sun shadows are currently enabled.
    /// </summary>
    public bool Enabled => _enabled;

    /// <summary>
    /// Current client shadow strength multiplier.
    /// </summary>
    public float StrengthScale => _strengthScale;

    /// <summary>
    /// Local preview time override in 0 to 1, negative means live map clock.
    /// </summary>
    public float TimeOverride => _timeOverride;

    /// <summary>
    /// 0 is off, 1 colours the floor by what the shadow code thinks it is, 2 paints the shadows solid black.
    /// </summary>
    public int DebugView { get; private set; }

    /// <summary>
    /// Last cycle time evaluated for the active map.
    /// </summary>
    public float LastCycleTime { get; private set; }

    /// <summary>
    /// Registered overlay instance used for live diagnostics.
    /// </summary>
    public SunShadowOverlay? Overlay { get; private set; }

    /// <summary>
    /// The sun model for the map the local eye is on. Check <see cref="SunState.Active"/> before using it.
    /// </summary>
    public SunState State { get; private set; }

    public override void Initialize()
    {
        base.Initialize();
        _cfg.OnValueChanged(CCVars.SunShadowsEnabled, OnEnabledChanged, true);
        _cfg.OnValueChanged(CCVars.SunShadowsStrength, OnStrengthChanged, true);
        _cfg.OnValueChanged(CCVars.SunShadowsTimeOverride, OnTimeOverrideChanged, true);
        _cfg.OnValueChanged(CCVars.SunShadowsDebug, OnDebugChanged, true);

        Overlay = new SunShadowOverlay(this);
        _overlay.AddOverlay(Overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _cfg.UnsubValueChanged(CCVars.SunShadowsEnabled, OnEnabledChanged);
        _cfg.UnsubValueChanged(CCVars.SunShadowsStrength, OnStrengthChanged);
        _cfg.UnsubValueChanged(CCVars.SunShadowsTimeOverride, OnTimeOverrideChanged);
        _cfg.UnsubValueChanged(CCVars.SunShadowsDebug, OnDebugChanged);

        _overlay.RemoveOverlay<SunShadowOverlay>();
        Overlay = null;
    }

    private void OnEnabledChanged(bool value)
    {
        _enabled = value;
        if (!value)
        {
            _strength = 0f;
            State = default;
        }
    }

    private void OnStrengthChanged(float value)
    {
        _strengthScale = Math.Clamp(value, 0f, 1.6f);
    }

    private void OnDebugChanged(int value)
    {
        DebugView = value;
    }

    private void OnTimeOverrideChanged(float value)
    {
        _timeOverride = value;
    }

    /// <summary>
    /// Refreshes the sun model for the specified map when another viewport or overlay asks before FrameUpdate matches it.
    /// </summary>
    public void EnsureMapState(MapId mapId)
    {
        if (!_enabled || mapId == MapId.Nullspace)
            return;

        if (State.Map != mapId || !State.Active)
            Refresh(mapId, 0f, snap: true);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        Refresh(_eye.CurrentMap, frameTime, snap: false);
    }

    private void Refresh(MapId mapId, float frameTime, bool snap)
    {
        // #Cythisiax Edited - allow disabling shadows live via CVar
        if (!_enabled)
        {
            _strength = 0f;
            _lastMap = mapId;
            State = default;
            return;
        }

        var mapUid = mapId == MapId.Nullspace ? EntityUid.Invalid : _map.GetMapOrInvalid(mapId);

        float cycle;
        var hasOverride = _timeOverride >= 0f;
        if (hasOverride)
        {
            if (!mapUid.IsValid() || !HasComp<DayNightCycleComponent>(mapUid))
            {
                _strength = 0f;
                _lastMap = mapId;
                State = default;
                return;
            }

            cycle = Wrap01(_timeOverride);
        }
        else if (!mapUid.IsValid() || !_cycle.TryGetCycleTime(mapUid, out cycle))
        {
            // nothing to draw here, reset so the next map fades in clean
            _strength = 0f;
            _lastMap = mapId;
            State = default;
            return;
        }

        LastCycleTime = cycle;

        // #Cythisiax Edited - arc maths moved into GetArc so the sky view can share it
        var up = GetArc(cycle, out var elevation, out var shapeT, out var isMoon);
        var baseStrength = up
            ? SmoothStep(0f, DegToRad(7f), elevation) * (isMoon ? MoonStrength : SunStrength)
            : 0f;

        // clouds and weather wash the shadows out
        var cloud = 0f;
        if (TryComp<NCCloudLayerComponent>(mapUid, out var cloudLayer))
            cloud = Math.Clamp(cloudLayer.CurrentOpacity, 0f, 1f);

        var weatherPercent = GetWeatherPercent(mapUid);

        var target = baseStrength * _strengthScale * (1f - 0.85f * cloud) * (1f - 0.7f * Math.Clamp(weatherPercent, 0f, 1f));

        // ease toward the target, snap when switching maps or scrubbing preview time
        if (snap || hasOverride || mapId != _lastMap)
            _strength = target;
        else
            _strength += (target - _strength) * (1f - MathF.Exp(-EaseRate * MathF.Min(frameTime, 0.25f)));

        _lastMap = mapId;

        if (_strength < 0.01f)
        {
            State = default;
            return;
        }

        var dir = GetArcPoint(shapeT);
        dir = dir.LengthSquared() > 0.0001f ? Vector2.Normalize(dir) : Vector2.UnitX;

        var tan = MathF.Tan(elevation);
        // #Cythisiax Edited - real sun length was way too long at dawn, so it eases off toward the cap
        var realLength = 1f / MathF.Max(tan, 0.0001f);
        var lenPerHeight = LongestShadow * (1f - MathF.Exp(-realLength / LongestShadow));
        var maxReach = MathF.Min(MaxHeight * lenPerHeight, MaxShadowReach);

        Vector3 sunTint;
        Vector3 shadowTint;
        if (isMoon)
        {
            sunTint = White;
            shadowTint = MoonShadow;
        }
        else
        {
            var golden = 1f - SmoothStep(DegToRad(6f), DegToRad(30f), elevation);
            sunTint = Vector3.Lerp(White, GoldenSun, golden * 0.6f);
            shadowTint = Vector3.Lerp(DayShadow, GoldenShadow, golden);
        }

        State = new SunState
        {
            Active = true,
            Map = mapId,
            SunDir = dir,
            Elevation = elevation,
            LenPerHeight = lenPerHeight,
            MaxReach = maxReach,
            Strength = _strength,
            ShadowTint = shadowTint,
            SunTint = sunTint,
            Softness = Softness,
        };
    }

    // #Cythisiax Added - sun and moon position for the look up sky, works with shadows off or clouded over
    /// <summary>
    /// Sun or moon position for a map with a day/night cycle, following the preview time override.
    /// </summary>
    public bool TryGetSkyState(EntityUid mapUid, out SunSkyState sky)
    {
        sky = default;
        if (!mapUid.IsValid() || !HasComp<DayNightCycleComponent>(mapUid))
            return false;

        float cycle;
        if (_timeOverride >= 0f)
            cycle = Wrap01(_timeOverride);
        else if (!_cycle.TryGetCycleTime(mapUid, out cycle))
            return false;

        var up = GetArc(cycle, out var elevation, out var shapeT, out var isMoon);

        float height;
        bool rising;
        var d = Wrap01(cycle - SunRise) / DayLength;
        if (d <= 1f)
        {
            height = MathF.Sin(MathF.PI * d);
            rising = d < 0.5f;
        }
        else
        {
            var sinceSet = (d - 1f) * DayLength;
            var toRise = 1f - d * DayLength;
            height = -Math.Clamp(MathF.Min(sinceSet, toRise) / ((1f - DayLength) * 0.5f), 0f, 1f);
            rising = toRise < sinceSet;
        }

        sky = new SunSkyState
        {
            CycleTime = cycle,
            ArcPoint = GetArcPoint(shapeT),
            Elevation = elevation,
            IsMoon = isMoon,
            IsUp = up,
            SunHeight = height,
            Rising = rising,
        };
        return true;
    }

    // #Cythisiax Added - shared by the shadows and the sky view
    private static bool GetArc(float cycle, out float elevation, out float shapeT, out bool isMoon)
    {
        isMoon = false;

        var d = Wrap01(cycle - SunRise) / DayLength;
        if (d <= 1f)
        {
            shapeT = d;
            elevation = MathF.Sin(MathF.PI * d) * MaxSunElevation;
            return true;
        }

        var m = Wrap01(cycle - MoonStart) / MoonLength;
        if (m <= 1f)
        {
            isMoon = true;
            shapeT = m;
            elevation = MathF.Sin(MathF.PI * m) * MoonPeak;
            return true;
        }

        shapeT = 0f;
        elevation = 0f;
        return false;
    }

    // #Cythisiax Added - east at 0, south at the half way point, west at 1
    private static Vector2 GetArcPoint(float shapeT)
    {
        var angle = MathF.PI * shapeT;
        return new Vector2(MathF.Cos(angle), -0.48f * MathF.Sin(angle));
    }

    /// <summary>
    /// Strongest weather strength (0-1) currently applied to the map, from Wizden weather status effects.
    /// </summary>
    private float GetWeatherPercent(EntityUid mapUid)
    {
        var percent = 0f;
        var query = EntityQueryEnumerator<WeatherStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out var uid, out _, out var status))
        {
            if (status.AppliedTo != mapUid)
                continue;

            // #Cythisiax Edited - use tuple entity uid instead of deprecated status.Owner
            percent = MathF.Max(percent, _weather.GetWeatherPercent((uid, status)));
        }

        return percent;
    }

    private static float Wrap01(float x)
    {
        return x - MathF.Floor(x);
    }

    private static float DegToRad(float deg)
    {
        return deg * MathF.PI / 180f;
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
