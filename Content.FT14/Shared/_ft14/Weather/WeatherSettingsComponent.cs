// #Cythisiax Added - fork weather settings (duration, chance, announcement, radiation, temperature) moved off the EE WeatherPrototype.
using Robust.Shared.Localization;

namespace Content.Shared._ft14.Weather;

/// <summary>
/// Extra settings for a weather status effect prototype (a <c>WeatherStatusEffect</c> entity) that Wizden's
/// own weather component does not have. Read by the map weather pool and by any weather system ported later.
/// Put this next to <c>WeatherStatusEffect</c> on the prototype.
/// </summary>
[RegisterComponent]
public sealed partial class WeatherSettingsComponent : Component
{
    /// <summary>
    /// How long this weather lasts, in seconds. Null keeps the length the map pool rolls.
    /// </summary>
    [DataField]
    public float? Duration;

    /// <summary>
    /// Chance of this weather being picked by the random weather roll. 0 keeps it out of the random rotation.
    /// </summary>
    [DataField]
    public int Chance = 1;

    /// <summary>
    /// Maps this weather may run on. Empty means any map.
    /// </summary>
    [DataField]
    public List<string> AllowedMaps = new();

    /// <summary>
    /// Temperature applied to floors under this weather, in kelvin. Null means no change.
    /// </summary>
    [DataField]
    public float? Temperature;

    /// <summary>
    /// If true, exposed players take radiation damage.
    /// </summary>
    [DataField]
    public bool Radioactive;

    /// <summary>
    /// Rads per second while exposed.
    /// </summary>
    [DataField]
    public float RadsPerSecond = 1f;

    /// <summary>
    /// Snow added (positive) or melted (negative) per tile per pass on exposed tiles.
    /// </summary>
    [DataField]
    public float SnowAccumulation;

    /// <summary>
    /// Announce this weather to the station when it starts.
    /// </summary>
    [DataField]
    public bool ShowMessage;

    [DataField]
    public LocId Message = string.Empty;

    /// <summary>
    /// Locale id of the announcement sender. Null uses the default sender.
    /// </summary>
    [DataField]
    public LocId? Sender;

    /// <summary>
    /// Radius around the viewer where the weather overlay is masked out, for dense weather that cuts sight lines.
    /// </summary>
    [DataField]
    public float VisibilityClearRadius;

    /// <summary>
    /// Width of the visual transition at the edge of <see cref="VisibilityClearRadius"/>.
    /// </summary>
    [DataField]
    public float VisibilityClearBuffer = 1f;
}
