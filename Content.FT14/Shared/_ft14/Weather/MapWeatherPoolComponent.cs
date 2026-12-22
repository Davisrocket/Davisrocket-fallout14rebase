// #Cythisiax Added - lets a map have its own weather list, like the Glowing Sea only getting fallout, ash and rad storms.
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Weather;

/// <summary>
/// Put this on a map and it rolls its own weather from the list here on its own timer, and the
/// normal random weather leaves it alone.
/// The keys are weather status effect prototype ids (<c>WeatherStatusEffect</c> entities, see
/// <c>Resources/Prototypes/_ft14/weather.yml</c>), not the old EE <c>weather</c> prototypes.
/// </summary>
[RegisterComponent]
public sealed partial class MapWeatherPoolComponent : Component
{
    /// <summary>
    /// The weather this map can get, and how likely each one is. Bigger number means it shows up more often.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<EntProtoId, int> Weather = new();

    /// <summary>
    /// Shortest and longest wait in minutes between one weather ending and the next one starting.
    /// </summary>
    [DataField]
    public float MinDelay = 10f;

    [DataField]
    public float MaxDelay = 25f;

    /// <summary>
    /// Shortest and longest time in minutes a weather lasts. A weather with its own
    /// <see cref="WeatherSettingsComponent.Duration"/> keeps that length instead.
    /// </summary>
    [DataField]
    public float MinDuration = 3f;

    [DataField]
    public float MaxDuration = 8f;

    /// <summary>
    /// When the next weather rolls. Empty while weather is running or before the first wait is picked.
    /// </summary>
    [ViewVariables]
    public TimeSpan? NextRoll;
}
