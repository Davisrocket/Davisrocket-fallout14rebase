// Aurora, noctilucent clouds and heat shimmer drawn with their own shader, same idea as the ash one.
// It also checks the time of day so night lights fade out in daylight and the heat fades out at night.

using System.Numerics;
using Content.Client._ft14.DayNightCycle;
using Content.Shared._ft14.Weather;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Weather;

public sealed partial class SkyGlowRenderer
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IEntitySystemManager _systems = default!;

    private static readonly ProtoId<ShaderPrototype> SkyGlowShader = "SkyGlow";
    private const float Wrap = 4096f;

    // same numbers the sun shadows use so the dusk lines up with them
    private const float SunRise = 0.98f;
    private const float DayLength = 0.70f;

    private readonly ShaderInstance _shader;
    private readonly Dictionary<string, SkyGlowState> _states = new();

    private sealed class SkyGlowState
    {
        public float Flow;
        public float Night = 1f;
        public float Dusk = 0.5f;
        public TimeSpan Last;
        public float Seed;
    }

    public SkyGlowRenderer()
    {
        IoCManager.InjectDependencies(this);
        _shader = _proto.Index(SkyGlowShader).InstanceUnique();
    }

    public void Draw(in OverlayDrawArgs args, string key, WeatherSettingsComponent? settings, SkyGlowLookComponent look, float alpha, Texture mask, Matrix3x2 invMatrix)
    {
        if (args.Viewport.Eye is not { } eye)
            return;

        var now = _timing.RealTime;
        if (!_states.TryGetValue(key, out var state))
        {
            state = new SkyGlowState { Last = now, Seed = _states.Count * 17.9f };
            _states[key] = state;
        }

        var dt = (float) Math.Clamp((now - state.Last).TotalSeconds, 0, 0.1);
        state.Last = now;

        state.Flow = (state.Flow + look.Speed * dt) % Wrap;

        // work out how dark it is, with no day night cycle on the map it just counts as a calm night
        var targetNight = 1f;
        var targetDusk = 0.5f;
        var cycle = _systems.GetEntitySystem<DayNightCycleClientSystem>();
        var mapSys = _systems.GetEntitySystem<SharedMapSystem>();
        var mapUid = mapSys.GetMapOrInvalid(args.MapId);
        if (mapUid.IsValid() && cycle.TryGetCycleTime(mapUid, out var time))
        {
            var d = (time - SunRise) - MathF.Floor(time - SunRise);
            d /= DayLength;

            // how high the sun is, 0 when it is down and 1 at high noon
            var height = d <= 1f ? MathF.Sin(MathF.PI * d) : 0f;
            targetNight = 1f - SmoothStep(0.0f, 0.35f, height);

            // dusk and dawn are the thin band where the sun is just near the horizon
            targetDusk = SmoothStep(0.0f, 0.12f, height) * (1f - SmoothStep(0.12f, 0.4f, height));
            if (height <= 0f)
            {
                // after sunset it stays a little lit for a while then goes fully dark
                var sinceDown = d > 1f ? (d - 1f) / ((1f / DayLength) - 1f) : 0f;
                targetDusk = MathF.Max(targetDusk, 1f - SmoothStep(0f, 0.25f, sinceDown));
            }
        }

        // eased so it never pops
        var ease = Math.Clamp(dt * 1.5f, 0f, 1f);
        state.Night += (targetNight - state.Night) * ease;
        state.Dusk += (targetDusk - state.Dusk) * ease;

        // now and then a big bright surge rolls through
        var t = (float) now.TotalSeconds + state.Seed;
        var peak = MathF.Max(MathF.Sin(t * 0.37f) * MathF.Sin(t * 0.61f + 1.3f), 0f);
        var surge = peak * peak * peak * Math.Clamp(look.Flicker, 0f, 1f);

        var mode = look.Mode.ToLowerInvariant() switch
        {
            "noctilucent" => 1f,
            "shimmer" => 2f,
            _ => 0f,
        };

        var eyePos = eye.Position.Position;
        var size = args.Viewport.Size;
        var eyePixel = Vector2.Transform(eyePos, invMatrix);
        var pixelsPerTile = EyeManager.PixelsPerMeter * args.Viewport.RenderScale.X / eye.Zoom.X;

        _shader.SetParameter("MASK_TEXTURE", mask);
        _shader.SetParameter("eyePos", eyePos);
        _shader.SetParameter("eyePixel", new Vector2(eyePixel.X, size.Y - eyePixel.Y));
        _shader.SetParameter("pixelsPerTile", pixelsPerTile);
        _shader.SetParameter("intensity", alpha);
        _shader.SetParameter("flow", state.Flow);
        _shader.SetParameter("mode", mode);
        _shader.SetParameter("strength", look.Strength);
        _shader.SetParameter("scale", MathF.Max(look.Scale, 0.05f));
        _shader.SetParameter("flicker", look.Flicker);
        _shader.SetParameter("surge", surge);
        _shader.SetParameter("nightOnly", look.NightOnly ? 1f : 0f);
        _shader.SetParameter("night", state.Night);
        _shader.SetParameter("dusk", state.Dusk);
        _shader.SetParameter("colorA", new Vector3(look.ColorA.R, look.ColorA.G, look.ColorA.B));
        _shader.SetParameter("colorB", new Vector3(look.ColorB.R, look.ColorB.G, look.ColorB.B));
        _shader.SetParameter("colorC", new Vector3(look.ColorC.R, look.ColorC.G, look.ColorC.B));

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
