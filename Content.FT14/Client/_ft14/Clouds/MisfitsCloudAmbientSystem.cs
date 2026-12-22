// #Cythisiax Added - ported from fork Content.Client/_Misfits/Clouds/MisfitsCloudAmbientSystem.cs.
// Client ambient light modulation: darkens map ambient light proportionally to cloud opacity, giving an overcast
// feel when clouds are heavy. The fork lerped MapLightComponent every frame after its own day/night system; on Wizden
// the LightCycle system raises LightCycleColorEvent each frame, so we join that event after the F14 day/night
// colour is in and blend on top of it. Needs the map to have a running LightCycleComponent (the day/night maps do).
using Content.Shared._ft14.Clouds;
using Content.Shared._ft14.DayNightCycle;
using Content.Shared.Light.EntitySystems;
using Robust.Shared.Maths;

namespace Content.Client._ft14.Clouds;

/// <summary>
/// Lerps the LightCycle colour toward <see cref="NCCloudLayerComponent.OvercastAmbientTint"/> based on the current
/// cloud opacity, giving a visually darker overcast feeling during cloud events.
///
/// Lerp formula per frame:
///   factor   = CurrentOpacity * OvercastAmbientBlend  (clamped 0-1)
///   newColor = Lerp(currentAmbient, OvercastAmbientTint, factor)
/// </summary>
public sealed partial class MisfitsCloudAmbientSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        // after the F14 day/night colour, which overwrites args.Color
        SubscribeLocalEvent<NCCloudLayerComponent, LightCycleColorEvent>(OnLightCycleColor,
            after: [typeof(DayNightCycleSystem)]);
    }

    private void OnLightCycleColor(Entity<NCCloudLayerComponent> ent, ref LightCycleColorEvent args)
    {
        var clouds = ent.Comp;

        // No visible clouds: leave the colour as it is.
        if (clouds.CurrentOpacity <= 0f)
            return;

        var factor = MathF.Min(clouds.CurrentOpacity * clouds.OvercastAmbientBlend, 1f);
        var current = args.Color;
        var tint = clouds.OvercastAmbientTint;

        // Manual per-channel lerp (same pattern as the day/night system).
        args.Color = new Color(
            current.R + (tint.R - current.R) * factor,
            current.G + (tint.G - current.G) * factor,
            current.B + (tint.B - current.B) * factor,
            current.A);
    }
}
