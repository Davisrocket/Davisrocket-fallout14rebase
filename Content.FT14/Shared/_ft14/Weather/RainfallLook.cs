// How a rain weather looks, streaks fall fast and straight where snow drifts and sways.
// Ported from the EE WeatherPrototype.Rainfall partial: now a component on the weather status effect prototype.
using Content.Shared.Audio;
using Robust.Shared.Audio;

namespace Content.Shared._ft14.Weather;

[RegisterComponent]
public sealed partial class RainfallLookComponent : Component
{
    [DataField]
    public float Density = 0.4f;

    // how long the streaks are, higher is a harder downpour
    [DataField]
    public float StreakLength = 1f;

    [DataField]
    public float FallSpeed = 9f;

    [DataField]
    public float Wind = 0.6f;

    [DataField]
    public float Gust = 0.6f;

    [DataField]
    public float Haze;

    [DataField]
    public float Splash = 0.5f;

    [DataField]
    public Color RainColor = new(0.72f, 0.79f, 0.88f);

    [DataField]
    public Color HazeColor = new(0.55f, 0.6f, 0.68f);

    // drops glow a little and shimmer so you can tell the rain is hot, 0 is normal rain
    [DataField]
    public float Glow;

    // colour of the lightning wash, the default is the usual near white
    [DataField]
    public Color FlashColor = new(0.92f, 0.95f, 1f);

    // average lightning strikes per minute, 0 is no lightning
    [DataField]
    public float Lightning;

    // thunder played a moment after a strike, the clips are not in the tree yet so no prototype sets this
    [DataField, AllowStereo]
    public SoundSpecifier? Thunder;

    // how much of the fall is small ice pellets that bounce, 0 is plain rain and 1 is mostly pellets
    [DataField]
    public float Sleet;

    // acid drops hiss on the ground and leave a little rising steam, 0 is none
    [DataField]
    public float Sizzle;

    // rain falling in bright sun, warm lit drops with sparkles and a faint rainbow, 0 is none
    [DataField]
    public float Sunlit;
}
