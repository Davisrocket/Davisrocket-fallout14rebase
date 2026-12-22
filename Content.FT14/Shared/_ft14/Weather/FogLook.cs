// Ported from the EE WeatherPrototype partial: now a component on the weather status effect prototype.
// How a fog or haze weather looks, used by ground fog, morning mist, radiation fog, wildfire smoke and the red cloud.
// Slow banks of thick air drift across the screen with clearer gaps between them.

namespace Content.Shared._ft14.Weather;

[RegisterComponent]
public sealed partial class FogLookComponent : Component
{
    // 0 to 1, how thick the banks get and how much of the screen they cover
    [DataField]
    public float Density = 0.5f;

    // size of one fog bank in tiles, bigger means wider slower looking banks
    [DataField]
    public float BankScale = 14f;

    // tiles per second the main banks roll along
    [DataField]
    public float Drift = 0.35f;

    // extra push in tiles per second that swells and fades like a breeze, negative blows left
    [DataField]
    public float Wind = 0.25f;

    // 0 to 1, how much the whole fog slowly breathes brighter and thicker
    [DataField]
    public float Pulse = 0.2f;

    // 0 to 1, how strongly the glow colour tints the fog
    [DataField]
    public float Glow;

    // 0 to 1, how many tiny bright specks hang inside the fog
    [DataField]
    public float Motes;

    // 0 to 1, how many glowing embers float through, they use the glow colour
    [DataField]
    public float Embers;

    // 0 to 1, how much darker billows and plumes show up in the thick parts
    [DataField]
    public float Dark;

    [DataField]
    public Color FogColor = new(0.78f, 0.8f, 0.82f);

    [DataField]
    public Color GlowColor = new(0.55f, 0.85f, 0.25f);

    [DataField]
    public Color DarkColor = new(0.35f, 0.37f, 0.4f);
}
