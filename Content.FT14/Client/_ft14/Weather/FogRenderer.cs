// Fog and haze drawn with their own shader, same idea as the ash and sand ones.
// Banks roll along slowly and a light breeze swells and fades so the fog never sits still.

using System.Numerics;
using Content.Shared._ft14.Weather;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Weather;

public sealed partial class FogRenderer
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<ShaderPrototype> FogShader = "Fog";
    private const float Wrap = 4096f;

    private readonly ShaderInstance _shader;
    private readonly Dictionary<string, FogState> _states = new();

    private sealed class FogState
    {
        public float Drift;
        public float Roll;
        public TimeSpan Last;
        public float Seed;
    }

    public FogRenderer()
    {
        IoCManager.InjectDependencies(this);
        _shader = _proto.Index(FogShader).InstanceUnique();
    }

    public void Draw(in OverlayDrawArgs args, string key, WeatherSettingsComponent? settings, FogLookComponent look, float alpha, Texture mask, Matrix3x2 invMatrix)
    {
        if (args.Viewport.Eye is not { } eye)
            return;

        var now = _timing.RealTime;
        if (!_states.TryGetValue(key, out var state))
        {
            state = new FogState { Last = now, Seed = _states.Count * 31.3f };
            _states[key] = state;
        }

        var dt = (float) Math.Clamp((now - state.Last).TotalSeconds, 0, 0.1);
        state.Last = now;

        // the breeze swells and fades so the banks speed up and slow down
        var t = (float) now.TotalSeconds + state.Seed;
        var breeze = 0.5f + 0.5f * MathF.Sin(t * 0.11f) * MathF.Sin(t * 0.047f + 1.3f);
        var speed = look.Drift + look.Wind * breeze;

        // the second layer rolls slower and a touch against the first so the banks shear past each other
        state.Drift = (state.Drift + speed * dt) % Wrap;
        state.Roll = (state.Roll + speed * 0.45f * dt) % Wrap;

        var eyePos = eye.Position.Position;
        var size = args.Viewport.Size;
        var eyePixel = Vector2.Transform(eyePos, invMatrix);
        var pixelsPerTile = EyeManager.PixelsPerMeter * args.Viewport.RenderScale.X / eye.Zoom.X;

        _shader.SetParameter("MASK_TEXTURE", mask);
        _shader.SetParameter("eyePos", eyePos);
        _shader.SetParameter("eyePixel", new Vector2(eyePixel.X, size.Y - eyePixel.Y));
        _shader.SetParameter("pixelsPerTile", pixelsPerTile);
        _shader.SetParameter("intensity", alpha);
        _shader.SetParameter("drift", state.Drift);
        _shader.SetParameter("roll", state.Roll);
        _shader.SetParameter("density", look.Density);
        _shader.SetParameter("bankScale", MathF.Max(look.BankScale, 1f));
        _shader.SetParameter("pulse", look.Pulse);
        _shader.SetParameter("glow", look.Glow);
        _shader.SetParameter("motes", look.Motes);
        _shader.SetParameter("embers", look.Embers);
        _shader.SetParameter("dark", look.Dark);
        _shader.SetParameter("fogColor", new Vector3(look.FogColor.R, look.FogColor.G, look.FogColor.B));
        _shader.SetParameter("glowColor", new Vector3(look.GlowColor.R, look.GlowColor.G, look.GlowColor.B));
        _shader.SetParameter("darkColor", new Vector3(look.DarkColor.R, look.DarkColor.G, look.DarkColor.B));
        _shader.SetParameter("clearRadius", settings?.VisibilityClearRadius ?? 0f);
        _shader.SetParameter("clearBuffer", settings?.VisibilityClearBuffer ?? 1f);

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
