// #Cythisiax Edited - snowfall shader renderer split out of SnowCoverSystem.cs, now driven by SnowfallLookComponent.
// Snow drawn with its own shader, flakes drift and sway down and land on the ground.

using System.Numerics;
using Content.Shared._ft14.Weather;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Weather;

public sealed partial class SnowfallRenderer
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<ShaderPrototype> SnowfallShader = "Snowfall";
    private const float Wrap = 8192f;

    private readonly ShaderInstance _shader;
    private readonly Dictionary<string, SnowfallState> _states = new();

    private sealed class SnowfallState
    {
        public float Fall;
        public float Drift;
        public TimeSpan Last;
        public float Seed;
    }

    public SnowfallRenderer()
    {
        IoCManager.InjectDependencies(this);
        _shader = _proto.Index(SnowfallShader).InstanceUnique();
    }

    public void Draw(in OverlayDrawArgs args, string key, WeatherSettingsComponent? settings, SnowfallLookComponent look, float alpha, Texture mask, Matrix3x2 invMatrix, bool lookingUp)
    {
        if (args.Viewport.Eye is not { } eye)
            return;

        var now = _timing.RealTime;
        if (!_states.TryGetValue(key, out var state))
        {
            state = new SnowfallState { Last = now, Seed = _states.Count * 13.7f };
            _states[key] = state;
        }

        var dt = (float) Math.Clamp((now - state.Last).TotalSeconds, 0, 0.1);
        state.Last = now;

        var t = (float) now.TotalSeconds + state.Seed;
        var wave = 0.6f * MathF.Sin(t * 0.13f) + 0.4f * MathF.Sin(t * 0.31f + 1.7f);
        var direction = look.Wind >= 0f ? 1f : -1f;
        var gust = MathF.Max(wave, 0f);
        var wind = look.Wind + direction * look.Gust * gust * gust - direction * 0.15f * look.Gust * MathF.Max(-wave, 0f);

        state.Drift = (state.Drift + wind * dt) % Wrap;
        state.Fall = (state.Fall + look.FallSpeed * (1f + 0.15f * gust) * dt) % Wrap;

        var eyePos = eye.Position.Position;
        var size = args.Viewport.Size;
        var eyePixel = Vector2.Transform(eyePos, invMatrix);
        var pixelsPerTile = EyeManager.PixelsPerMeter * args.Viewport.RenderScale.X / eye.Zoom.X;

        _shader.SetParameter("MASK_TEXTURE", mask);
        _shader.SetParameter("eyePos", eyePos);
        _shader.SetParameter("eyePixel", new Vector2(eyePixel.X, size.Y - eyePixel.Y));
        _shader.SetParameter("pixelsPerTile", pixelsPerTile);
        _shader.SetParameter("intensity", alpha);
        _shader.SetParameter("fall", state.Fall);
        _shader.SetParameter("drift", state.Drift);
        _shader.SetParameter("density", look.Density);
        _shader.SetParameter("flakeSize", look.FlakeSize);
        _shader.SetParameter("sway", look.Sway);
        _shader.SetParameter("haze", look.Haze);
        _shader.SetParameter("landing", lookingUp ? 0f : look.Landing);
        _shader.SetParameter("flakeColor", new Vector3(look.FlakeColor.R, look.FlakeColor.G, look.FlakeColor.B)); // #Cythisiax Added - tinted snow
        _shader.SetParameter("hazeColor", new Vector3(look.HazeColor.R, look.HazeColor.G, look.HazeColor.B)); // #Cythisiax Added - tinted snow
        _shader.SetParameter("glow", look.Glow); // #Cythisiax Added - glowing flakes for radioactive snow
        _shader.SetParameter("whiteout", look.Whiteout);
        _shader.SetParameter("clearRadius", settings?.VisibilityClearRadius ?? 0f);
        _shader.SetParameter("clearBuffer", settings?.VisibilityClearBuffer ?? 1f);

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
