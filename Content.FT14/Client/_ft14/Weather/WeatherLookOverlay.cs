// #Cythisiax Added - draws the weathers that have their own shader look (rain, snow, ash and motes, sand, hail, fog, sky glow).
// Wizden's StencilOverlay only scrolls a sprite over the map for every weather. Weather status effects that carry one
// of the look components here are drawn by this overlay instead (StencilOverlay skips them, see needs-14a.md).
// The tile mask is Wizden's own "weather-blocked" grid stencil, so roofed and blocked tiles stay clear.
using Content.Client._ft14.DayNightCycle;
using Content.Client.Light.EntitySystems;
using Content.Client.Parallax;
using Content.Client.Weather;
using Content.Shared._ft14.Weather;
using Content.Shared.Light.Components;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Weather;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Client._ft14.Weather;

public sealed partial class WeatherLookOverlay : Overlay
{
    [Dependency] private IEntityManager _entManager = default!;

    private readonly SharedMapSystem _map;
    private readonly WeatherSystem _weather;
    private readonly GridStencilSystem _gridStencil;
    private readonly InteriorRoofSystem _roofs;

    private readonly SnowfallRenderer _snowfall = new();
    private readonly RainfallRenderer _rainfall = new();
    private readonly ParticulateRenderer _particulate = new();
    private readonly SandstormRenderer _sandstorm = new();
    private readonly HailRenderer _hail = new();
    private readonly FogRenderer _fog = new();
    private readonly SkyGlowRenderer _skyGlow = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public WeatherLookOverlay()
    {
        IoCManager.InjectDependencies(this);
        _map = _entManager.System<SharedMapSystem>();
        _weather = _entManager.System<WeatherSystem>();
        _gridStencil = _entManager.System<GridStencilSystem>();
        _roofs = _entManager.System<InteriorRoofSystem>();

        // one above Wizden's StencilOverlay so the shader weather sits on top of any scrolling weather
        ZIndex = ParallaxSystem.ParallaxZIndex + 2;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // #Cythisiax Edited - no rain across the ceiling when you look up indoors
        return args.MapId != MapId.Nullspace && !_roofs.HidesWeather(args.Viewport.Eye);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var mapUid = _map.GetMapOrInvalid(args.MapId);
        var invMatrix = args.Viewport.GetWorldToLocalMatrix();
        Texture? mask = null;
        // #Cythisiax Added - looking up there is no ground on screen, so nothing splashes or lands
        var lookingUp = InteriorRoofOverlay.IsLookingUp(args.Viewport.Eye, out _);

        var query = _entManager.EntityQueryEnumerator<WeatherStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out var uid, out _, out var status))
        {
            if (status.AppliedTo != mapUid || !WeatherLooks.HasShaderLook(_entManager, uid))
                continue;

            var alpha = _weather.GetWeatherPercent((uid, status));
            if (alpha <= 0f)
                continue;

            // the blocked-tile mask only gets built once a shader weather is actually on the map
            mask ??= _gridStencil.GetTileStencil(args,
                "weather-blocked",
                "weather-blocked-grid-stencil",
                (grid, tile) =>
                {
                    _entManager.TryGetComponent(grid.Owner, out RoofComponent? roofComp);
                    return !_weather.CanWeatherAffect((grid.Owner, grid.Comp, roofComp), tile);
                }).Texture;

            _entManager.TryGetComponent(uid, out WeatherSettingsComponent? settings);
            var key = _entManager.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID ?? string.Empty;

            if (_entManager.TryGetComponent(uid, out SnowfallLookComponent? snowfall))
                _snowfall.Draw(args, key, settings, snowfall, alpha, mask, invMatrix, lookingUp);
            else if (_entManager.TryGetComponent(uid, out RainfallLookComponent? rainfall))
                _rainfall.Draw(args, key, settings, rainfall, alpha, mask, invMatrix, lookingUp);
            else if (_entManager.TryGetComponent(uid, out ParticulateLookComponent? particulate))
                _particulate.Draw(args, key, settings, particulate, alpha, mask, invMatrix);
            else if (_entManager.TryGetComponent(uid, out SandstormLookComponent? sandstorm))
                _sandstorm.Draw(args, key, settings, sandstorm, alpha, mask, invMatrix);
            else if (_entManager.TryGetComponent(uid, out HailLookComponent? hail))
                _hail.Draw(args, key, settings, hail, alpha, mask, invMatrix, lookingUp);
            else if (_entManager.TryGetComponent(uid, out FogLookComponent? fog))
                _fog.Draw(args, key, settings, fog, alpha, mask, invMatrix);
            else if (_entManager.TryGetComponent(uid, out SkyGlowLookComponent? skyGlow))
                _skyGlow.Draw(args, key, settings, skyGlow, alpha, mask, invMatrix);
        }

        args.WorldHandle.UseShader(null);
        args.WorldHandle.SetTransform(System.Numerics.Matrix3x2.Identity);
    }
}

public sealed partial class WeatherLookOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new WeatherLookOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<WeatherLookOverlay>();
    }
}
