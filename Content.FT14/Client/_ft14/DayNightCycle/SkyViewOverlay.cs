// #Cythisiax Added - paints the sky over the space backdrop when you look up on a map with a day and night cycle
// it sits just above the parallax so grids, mobs and weather still draw on top of it like before
// the sun and moon follow the same arc as the ground shadows

using System.Numerics;
using Content.Client._ft14.ZLevels.Core;
using Content.Client.Parallax;
using Content.Client.Viewport;
using Content.Client.Weather;
using Content.Shared._ft14.Clouds;
using Content.Shared._ft14.Weather;
using Content.Shared._ft14.ZLevels.Core.Components;
using Content.Shared.Parallax.Biomes;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Weather;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._ft14.DayNightCycle;

public sealed partial class SkyViewOverlay : Overlay
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<ShaderPrototype> SkyViewShader = "FT14SkyView";

    // how far from the middle of the screen the sun rises and sets, as a share of the screen size
    private const float ArcSize = 0.42f;

    private static readonly Vector3 SunHigh = new(1.0f, 0.97f, 0.82f);
    private static readonly Vector3 SunLow = new(1.0f, 0.60f, 0.24f);
    private static readonly Vector3 SunGlowHigh = new(1.0f, 0.95f, 0.78f);
    private static readonly Vector3 SunGlowLow = new(1.0f, 0.55f, 0.26f);
    private static readonly Vector3 MoonColor = new(0.86f, 0.88f, 0.93f);
    private static readonly Vector3 MoonGlow = new(0.50f, 0.60f, 0.85f);

    // sky colours by sun height, -1 is midnight and 1 is noon
    // the dawn pair is used from midnight to noon and the dusk pair for the rest
    private static readonly SkyKey[] Keys =
    {
        new(-1.00f, new(0.02f, 0.03f, 0.08f), new(0.05f, 0.08f, 0.17f), new(0.02f, 0.03f, 0.08f), new(0.05f, 0.08f, 0.17f)),
        new(-0.45f, new(0.04f, 0.06f, 0.15f), new(0.10f, 0.15f, 0.30f), new(0.04f, 0.06f, 0.15f), new(0.10f, 0.15f, 0.30f)),
        // blue hour
        new(-0.20f, new(0.11f, 0.17f, 0.38f), new(0.38f, 0.37f, 0.60f), new(0.10f, 0.14f, 0.35f), new(0.30f, 0.30f, 0.55f)),
        // sun on the horizon
        new(0.00f, new(0.28f, 0.38f, 0.64f), new(0.96f, 0.62f, 0.55f), new(0.22f, 0.22f, 0.46f), new(0.94f, 0.43f, 0.23f)),
        // golden hour
        new(0.22f, new(0.37f, 0.57f, 0.83f), new(0.98f, 0.82f, 0.60f), new(0.34f, 0.47f, 0.73f), new(0.98f, 0.70f, 0.38f)),
        // morning and afternoon
        new(0.55f, new(0.30f, 0.56f, 0.87f), new(0.70f, 0.84f, 0.95f), new(0.29f, 0.54f, 0.85f), new(0.73f, 0.82f, 0.91f)),
        new(1.00f, new(0.21f, 0.48f, 0.86f), new(0.62f, 0.80f, 0.96f), new(0.21f, 0.48f, 0.86f), new(0.62f, 0.80f, 0.96f)),
    };

    private readonly ShaderInstance _shader;
    private readonly SunStateSystem _sun;
    private readonly CMUClientZLevelsSystem _zLevels;
    private readonly SharedMapSystem _map;
    private readonly InteriorRoofSystem _roofs;
    private readonly IOverlayManager _overlays;
    private readonly WeatherSystem _weather;

    // filled by BeforeDraw for the Draw call right after it
    private SunSkyState _sky;
    private float _cloud;
    private InteriorRoof? _roof;
    private SkyWeather _skyWeather;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    public SkyViewOverlay()
    {
        IoCManager.InjectDependencies(this);
        _shader = _proto.Index(SkyViewShader).InstanceUnique();
        _sun = _entManager.System<SunStateSystem>();
        _zLevels = _entManager.System<CMUClientZLevelsSystem>();
        _map = _entManager.System<SharedMapSystem>();
        _roofs = _entManager.System<InteriorRoofSystem>();
        _overlays = IoCManager.Resolve<IOverlayManager>();
        _weather = _entManager.System<WeatherSystem>();
        ZIndex = ParallaxSystem.ParallaxZIndex + 1;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // only the last pass of a real look up, so faint mode and stair peeking stay as they were
        if (args.Viewport.Eye is not ScalingViewport.ZEye { IsFinalPass: true } eye)
            return false;

        // depth 0 is your own level and only counts when looking up with nothing above you
        if (eye.Depth < 0 || eye.Depth == 0 && !eye.BlurCurrentLevel)
            return false;

        var drawnMap = args.MapUid;
        if (!drawnMap.IsValid())
            return false;

        // no sky underground
        if (_entManager.TryGetComponent(drawnMap, out CMUZLevelMapComponent? level) && level.Depth < 0)
            return false;

        // #Cythisiax Added - no sky from under a roof, a taller building gets ceiling where the sky would have been
        _roof = null;
        if (_roofs.TryGetRoof(eye.BaseMapId, eye.Position.Position, out var roof))
        {
            _roof = roof;
            // the roof overlay covers the whole view by itself in this case
            return !roof.SingleStorey;
        }

        // biome maps have no space backdrop to replace
        if (_entManager.HasComponent<BiomeComponent>(drawnMap))
            return false;

        // your own level first so the sun matches the shadows around you, then the ground
        var clock = _map.GetMapOrInvalid(eye.BaseMapId);
        if (!_sun.TryGetSkyState(clock, out _sky))
        {
            if (_zLevels.TryGetZNetwork(drawnMap, out var network) &&
                _zLevels.TryGetMapAtDepth(network.Value, 0, out var ground))
            {
                clock = ground;
            }
            else
            {
                clock = drawnMap;
            }

            if (!_sun.TryGetSkyState(clock, out _sky))
                return false;
        }

        _cloud = 0f;
        if (_entManager.TryGetComponent(clock, out NCCloudLayerComponent? clouds))
            _cloud = Math.Clamp(clouds.CurrentOpacity, 0f, 1f);

        FindWeather(drawnMap, clock);

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye is not { } eye)
            return;

        if (_roof != null)
        {
            if (_overlays.TryGetOverlay<InteriorRoofOverlay>(out var ceiling))
                ceiling.DrawRoof(args.WorldHandle, args.WorldBounds, _roof);
            return;
        }

        var size = new Vector2(args.Viewport.Size.X, args.Viewport.Size.Y);
        var height = _sky.SunHeight;
        GetSkyColors(height, _sky.Rising, out var zenith, out var horizon);

        // the brighter ring around the edge looks like a coloured vignette while the sun is low, so it is only there in full day
        horizon = Vector3.Lerp(zenith, horizon, Math.Clamp((height - 0.22f) / 0.33f, 0f, 1f));

        // clouds pull the sky toward a flat grey of the same brightness
        var grey = _cloud * 0.6f;
        zenith = Vector3.Lerp(zenith, ToGrey(zenith), grey);
        horizon = Vector3.Lerp(horizon, ToGrey(horizon), grey);

        // turn the world arc into screen space so it stays right if the camera is turned
        var arc = _sky.ArcPoint;
        var local = Vector2.TransformNormal(arc, args.Viewport.GetWorldToLocalMatrix());
        local = local.LengthSquared() > 0.0001f ? Vector2.Normalize(local) * arc.Length() : Vector2.Zero;

        // screen space counts y downward and the shader counts it upward
        var bodyPos = size * 0.5f + new Vector2(local.X, -local.Y) * size * ArcSize;

        var clear = 1f - 0.75f * _cloud;
        var bodyAlpha = 0f;
        var glow = 0f;
        var bodyColor = MoonColor;
        var glowColor = MoonGlow;
        if (_sky.IsUp)
        {
            var fade = SmoothStep(0f, 0.07f, _sky.Elevation);
            bodyAlpha = fade * clear;
            if (_sky.IsMoon)
            {
                glow = 0.45f * fade * clear;
            }
            else
            {
                // warm when low, roughly 6 to 30 degrees like the shadow tint
                var low = 1f - SmoothStep(0.10f, 0.52f, _sky.Elevation);
                bodyColor = Vector3.Lerp(SunHigh, SunLow, low);
                glowColor = Vector3.Lerp(SunGlowHigh, SunGlowLow, low);
                glow = (0.7f + 0.25f * low) * fade * clear;
            }
        }

        var stars = (1f - SmoothStep(-0.40f, -0.02f, height)) * (1f - 0.85f * _cloud);

        // one game art pixel on screen
        var artPixel = MathF.Max(1f, MathF.Round(args.Viewport.RenderScale.X / MathF.Max(eye.Zoom.X, 0.01f)));

        _shader.SetParameter("resolution", size);
        _shader.SetParameter("artPixel", artPixel);
        _shader.SetParameter("bodyPos", bodyPos);
        _shader.SetParameter("bodyColor", bodyColor);
        _shader.SetParameter("bodyAlpha", bodyAlpha);
        _shader.SetParameter("moon", _sky.IsMoon ? 1f : 0f);
        _shader.SetParameter("glowColor", glowColor);
        _shader.SetParameter("glow", glow);
        _shader.SetParameter("zenith", zenith);
        _shader.SetParameter("horizon", horizon);
        _shader.SetParameter("stars", stars);

        // the cloud deck is as bright as the sky behind it, bad weather makes it darker
        var bright = Vector3.Dot(ToGrey(Vector3.Lerp(zenith, horizon, 0.5f)), Vector3.UnitX) * (1.15f - 0.75f * _skyWeather.Dark);
        // never pitch black, you should still see the storm rolling at night
        bright = MathF.Max(bright, 0.11f);
        // only half of the weather colour, a full one turns the sky neon
        var tint = Vector3.Lerp(Vector3.One, _skyWeather.Tint / MathF.Max(ToGrey(_skyWeather.Tint).X, 0.05f), 0.5f);
        _shader.SetParameter("cover", _skyWeather.Cover);
        _shader.SetParameter("cloudLight", tint * bright);
        _shader.SetParameter("cloudDark", tint * bright * 0.68f);
        _shader.SetParameter("flash", _skyWeather.Flash);
        _shader.SetParameter("flashColor", _skyWeather.FlashColor);

        var handle = args.WorldHandle;
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }

    // #Cythisiax Added - a storm fills the sky with cloud, whichever weather hides the most of it wins
    private void FindWeather(EntityUid drawnMap, EntityUid clock)
    {
        _skyWeather = new SkyWeather { Tint = Vector3.One, FlashColor = Vector3.One };

        var query = _entManager.EntityQueryEnumerator<WeatherStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out var uid, out _, out var status))
        {
            if (status.AppliedTo != drawnMap && status.AppliedTo != clock)
                continue;

            float cover;
            float dark;
            Color tint;
            if (_entManager.TryGetComponent(uid, out RainfallLookComponent? rain))
            {
                // sun showers keep their sun
                cover = (0.75f + 0.5f * rain.Density) * (1f - 0.75f * Math.Clamp(rain.Sunlit, 0f, 1f));
                dark = 0.35f * rain.Density + 0.6f * rain.Haze + (rain.Lightning > 0f ? 0.3f : 0f);
                if (rain.Sunlit > 0f)
                    dark = -0.25f; // white fluffy ones
                tint = rain.Sunlit > 0f ? Color.White : rain.HazeColor;

                var flash = RainLightning.Flash(_timing.CurTime, rain.Lightning) * Math.Clamp(_weather.GetWeatherPercent((uid, status)), 0f, 1f);
                if (flash > _skyWeather.Flash)
                {
                    _skyWeather.Flash = flash;
                    _skyWeather.FlashColor = ToVector(rain.FlashColor);
                }
            }
            else if (_entManager.TryGetComponent(uid, out SnowfallLookComponent? snow))
            {
                cover = 0.8f + 0.5f * snow.Density;
                dark = 0.2f * snow.Density;
                tint = snow.HazeColor;
            }
            else if (_entManager.TryGetComponent(uid, out HailLookComponent? hail))
            {
                cover = 1f;
                dark = 0.4f;
                tint = hail.HazeColor;
            }
            else if (_entManager.TryGetComponent(uid, out FogLookComponent? fog))
            {
                cover = 1.3f * fog.Density;
                dark = 0.3f * fog.Dark;
                tint = fog.FogColor;
            }
            else if (_entManager.TryGetComponent(uid, out SandstormLookComponent? sand))
            {
                cover = 2.2f * sand.Haze;
                dark = 0.4f * sand.Haze;
                tint = sand.HazeColor;
            }
            else if (_entManager.TryGetComponent(uid, out ParticulateLookComponent? dust))
            {
                cover = 1.5f * dust.Haze;
                dark = 0.6f * dust.Haze;
                tint = dust.HazeColor;
            }
            else
            {
                // northern lights and the like want a clear sky
                continue;
            }

            // clouds roll in and out with the weather
            var percent = Math.Clamp(_weather.GetWeatherPercent((uid, status)), 0f, 1f);
            cover = Math.Clamp(cover, 0f, 1f) * percent;
            if (cover <= _skyWeather.Cover)
                continue;

            _skyWeather.Cover = cover;
            _skyWeather.Dark = Math.Clamp(dark, -0.25f, 1f);
            _skyWeather.Tint = ToVector(tint);
        }
    }

    private static Vector3 ToVector(Color color)
    {
        return new Vector3(color.R, color.G, color.B);
    }

    private struct SkyWeather
    {
        public float Cover;
        public float Dark;
        public Vector3 Tint;
        public float Flash;
        public Vector3 FlashColor;
    }

    private static void GetSkyColors(float height, bool rising, out Vector3 zenith, out Vector3 horizon)
    {
        var next = 1;
        while (next < Keys.Length - 1 && height > Keys[next].Height)
        {
            next++;
        }

        var a = Keys[next - 1];
        var b = Keys[next];
        var t = Math.Clamp((height - a.Height) / (b.Height - a.Height), 0f, 1f);
        zenith = Vector3.Lerp(rising ? a.DawnZenith : a.DuskZenith, rising ? b.DawnZenith : b.DuskZenith, t);
        horizon = Vector3.Lerp(rising ? a.DawnHorizon : a.DuskHorizon, rising ? b.DawnHorizon : b.DuskHorizon, t);
    }

    private static Vector3 ToGrey(Vector3 color)
    {
        var light = color.X * 0.3f + color.Y * 0.6f + color.Z * 0.1f;
        return new Vector3(light, light, light);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private readonly struct SkyKey
    {
        public readonly float Height;
        public readonly Vector3 DawnZenith;
        public readonly Vector3 DawnHorizon;
        public readonly Vector3 DuskZenith;
        public readonly Vector3 DuskHorizon;

        public SkyKey(float height, Vector3 dawnZenith, Vector3 dawnHorizon, Vector3 duskZenith, Vector3 duskHorizon)
        {
            Height = height;
            DawnZenith = dawnZenith;
            DawnHorizon = dawnHorizon;
            DuskZenith = duskZenith;
            DuskHorizon = duskHorizon;
        }
    }
}

public sealed partial class SkyViewOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new SkyViewOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<SkyViewOverlay>();
    }
}
