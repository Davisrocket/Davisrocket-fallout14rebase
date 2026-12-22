// How a snowfall weather looks.
// Ported from the EE WeatherPrototype.Snowfall partial: now a component on the weather status effect prototype.

namespace Content.Shared._ft14.Weather;

[RegisterComponent]
public sealed partial class SnowfallLookComponent : Component
{
    [DataField]
    public float Density = 0.4f;

    [DataField]
    public float FlakeSize = 1f;

    [DataField]
    public float FallSpeed = 1.5f;

    [DataField]
    public float Wind = 0.3f;

    [DataField]
    public float Gust = 0.5f;

    [DataField]
    public float Sway = 1f;

    [DataField]
    public float Haze;

    [DataField]
    public float Landing = 0.5f;

    // flake and haze colours so other snow types like radioactive snow can tint the fall
    [DataField]
    public Color FlakeColor = new(0.95f, 0.97f, 1f);

    [DataField]
    public Color HazeColor = new(0.84f, 0.87f, 0.92f);

    // makes the flakes pulse a little brighter, used for radioactive snow
    [DataField]
    public float Glow;

    // blizzard strength, sideways streaks and a thick white haze, 0 is normal snow and 1 is near whiteout
    [DataField]
    public float Whiteout;
}
