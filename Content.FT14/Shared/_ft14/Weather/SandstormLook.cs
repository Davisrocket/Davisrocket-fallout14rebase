// How a sandstorm looks, used by the sand weathers.
// Grains and dust streaks blow sideways across the screen and a brown haze hangs over everything.
// Ported from the EE WeatherPrototype.Sandstorm partial: now a component on the weather status effect prototype.

namespace Content.Shared._ft14.Weather;

[RegisterComponent]
public sealed partial class SandstormLookComponent : Component
{
    [DataField]
    public float Density = 0.5f;

    [DataField]
    public float GrainSize = 1f;

    // tiles per second, negative blows left
    [DataField]
    public float Wind = 2.5f;

    [DataField]
    public float Gust = 1.5f;

    [DataField]
    public float Haze = 0.5f;

    // 0 to 1, how much of a solid wall of dust rolls through
    [DataField]
    public float Wall;

    // 0 to 1, a tall dark dust front with billowing edges that sweeps across the view over time, like a haboob
    [DataField]
    public float Front;

    // 0 to 1, how many spinning dust devils wander around, there are never more than a few
    [DataField]
    public float Devils;

    [DataField]
    public Color SandColor = new(0.78f, 0.6f, 0.36f);

    [DataField]
    public Color HazeColor = new(0.5f, 0.38f, 0.24f);
}
