// #Cythisiax Added - ported from fork Content.Shared/_NC/DayNightCycle/DayNightCycleSystem.cs
// The fork's keyed colour curve now rides on Wizden LightCycle: the client raises LightCycleColorEvent every frame
// and this system swaps in the interpolated, tinted colour. Round-start anchoring and the clock come from LightCycle.
using Content.Shared.Light.EntitySystems;
using Robust.Shared.Maths;

namespace Content.Shared._ft14.DayNightCycle;

public sealed class DayNightCycleSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<DayNightCycleComponent, LightCycleColorEvent>(OnLightCycleColor);
    }

    private void OnLightCycleColor(Entity<DayNightCycleComponent> ent, ref LightCycleColorEvent args)
    {
        // LightCycle time is seconds since round start (can be negative in the lobby). Clamp so pre-round sits at dawn, like the fork.
        var durationSeconds = ent.Comp.CycleDurationMinutes * 60f;
        if (durationSeconds <= 0f)
            return;

        var normalized = (MathF.Max(0f, args.Time) % durationSeconds) / durationSeconds;
        var color = GetInterpolatedColor(ent.Comp, normalized);

        // a map can tint its whole day and night, white means no change
        var tint = ent.Comp.Tint;
        args.Color = new Color(color.R * tint.R, color.G * tint.G, color.B * tint.B);
    }

    /// <summary>
    /// Returns the interpolated colour for <paramref name="time"/> (0-1 normalized position within the cycle).
    /// </summary>
    public static Color GetInterpolatedColor(DayNightCycleComponent component, float time)
    {
        var entries = component.TimeEntries;
        if (entries.Count == 0)
            return Color.White;

        if (entries.Count == 1)
            return Color.FromHex(entries[0].ColorHex);

        for (int i = 0; i < entries.Count - 1; i++)
        {
            if (time >= entries[i].Time && time <= entries[i + 1].Time)
            {
                var t = (time - entries[i].Time) / (entries[i + 1].Time - entries[i].Time);
                return InterpolateHexColors(entries[i].ColorHex, entries[i + 1].ColorHex, t);
            }
        }

        // Wrap between the last and first entry
        var lastEntry = entries[^1];
        var firstEntry = entries[0];
        var wrappedT = (time - lastEntry.Time) / (1f + firstEntry.Time - lastEntry.Time);
        return InterpolateHexColors(lastEntry.ColorHex, firstEntry.ColorHex, wrappedT);
    }

    private static Color InterpolateHexColors(string hexColor1, string hexColor2, float t)
    {
        var color1 = Color.FromHex(hexColor1);
        var color2 = Color.FromHex(hexColor2);
        return new Color(
            color1.R + (color2.R - color1.R) * t,
            color1.G + (color2.G - color1.G) * t,
            color1.B + (color2.B - color1.B) * t);
    }
}
