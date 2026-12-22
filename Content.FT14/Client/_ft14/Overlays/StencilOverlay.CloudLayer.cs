// #Cythisiax Added - ported from fork Content.Client/Overlays/StencilOverlay.CloudLayer.cs.
// Partial of Wizden's StencilOverlay (Content.FT14 is compiled into Content.Client, so the partial links up).
// Wizden now builds its tile masks with GridStencilSystem instead of a hand-rolled render target, so the cloud
// mask rides on the same call as the weather overlay: tiles weather cannot reach (roofed or blocked) are masked out.
// Called from StencilOverlay.Draw (one-line hook, annotated there).
using System.Numerics;
using Content.Shared._ft14.Clouds;
using Content.Shared.Light.Components;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Overlays;

public sealed partial class StencilOverlay
{
    private static readonly ProtoId<ShaderPrototype> CloudStencilClear = "StencilClear";

    private void DrawCloudLayer(in OverlayDrawArgs args, NCCloudLayerComponent component)
    {
        if (!component.IsActive || component.CurrentOpacity <= 0f)
            return;

        var worldHandle = args.WorldHandle;
        var worldAABB = args.WorldAABB;
        var worldBounds = args.WorldBounds;
        var eyePosition = args.Viewport.Eye?.Position.Position ?? Vector2.Zero;

        if (!_protoManager.TryIndex(new ProtoId<ShaderPrototype>(component.MaskShaderPrototype), out var maskPrototype))
            return;

        if (!_protoManager.TryIndex(new ProtoId<ShaderPrototype>(component.DrawShaderPrototype), out var drawPrototype))
            return;

        worldHandle.SetTransform(Matrix3x2.Identity);

        if (component.RespectWeatherBlockers)
        {
            // Same key and predicate as DrawWeather, so the mask is shared inside a frame when both are drawing.
            var stencil = _gridStencil.GetTileStencil(args,
                "weather-blocked",
                "weather-blocked-grid-stencil",
                (grid, tile) =>
                {
                    _entManager.TryGetComponent(grid.Owner, out RoofComponent? roofComp);
                    return !_weather.CanWeatherAffect((grid.Owner, grid.Comp, roofComp), tile);
                });

            worldHandle.UseShader(maskPrototype.Instance());
            worldHandle.DrawTextureRect(stencil.Texture, worldBounds);
        }
        else
        {
            // Nothing to mask: wipe whatever an earlier draw left in the stencil buffer so clouds cover everything.
            worldHandle.UseShader(_protoManager.Index(CloudStencilClear).Instance());
            worldHandle.DrawRect(worldBounds, Color.White);
        }

        var curTime = _timing.RealTime;
        var sprite = _sprite.GetFrame(new SpriteSpecifier.Texture(component.TexturePath), curTime);

        worldHandle.UseShader(drawPrototype.Instance());
        var alpha = MathHelper.Clamp(component.Opacity * component.CurrentOpacity, 0f, 1f);
        var modulate = component.Tint.WithAlpha(alpha);
        _parallax.DrawParallax(worldHandle, worldAABB, sprite, curTime, eyePosition, component.DriftPerSecond,
            scale: component.Scale, modulate: modulate);

        worldHandle.SetTransform(Matrix3x2.Identity);
        worldHandle.UseShader(null);
    }
}
