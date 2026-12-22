// Ported from the EE WeatherPrototype partial: now a component on the weather status effect prototype.
// How a sky light weather looks, used by the aurora, noctilucent cloud and heat shimmer weathers.
// It is light washing over the ground and a faint glow in the air, there is no sky dome since the game is top down.

namespace Content.Shared._ft14.Weather;

[RegisterComponent]
public sealed partial class SkyGlowLookComponent : Component
{
    // aurora, noctilucent or shimmer
    [DataField]
    public string Mode = "aurora";

    // 0 to 1, how bright the whole thing gets
    [DataField]
    public float Strength = 0.6f;

    // how fast the ribbons and bands crawl
    [DataField]
    public float Speed = 1f;

    // bigger makes wider ribbons and bands, smaller packs them tighter
    [DataField]
    public float Scale = 1f;

    // 0 to 1, how much the light flickers and how hard the odd bright surge hits
    [DataField]
    public float Flicker = 0.1f;

    // true means it fades away completely in daylight
    [DataField]
    public bool NightOnly = true;

    // aurora is the green body, noctilucent is electric blue, shimmer is the bleached heat tint
    [DataField]
    public Color ColorA = new(0.2f, 1f, 0.45f);

    // aurora is the pink lower edge, noctilucent is silver, shimmer is the bright haze
    [DataField]
    public Color ColorB = new(1f, 0.35f, 0.7f);

    // aurora is the violet upper edge, noctilucent is pale cyan, shimmer is the dark band
    [DataField]
    public Color ColorC = new(0.5f, 0.3f, 1f);
}
