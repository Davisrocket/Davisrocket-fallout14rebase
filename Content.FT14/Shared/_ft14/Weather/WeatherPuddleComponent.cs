// #Misfits Change Add: Rain puddle spawning configuration, moved from the EE WeatherPrototype partial onto
// the weather status effect prototype. Read by the rain puddle system (still pending in F14Pending, see the port note).
// Puddle volume is intentionally capped below the fluid spreader overflow (20 u) so puddles stay put.
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Weather;

/// <summary>
/// Adds rain-puddle spawning fields to a weather status effect prototype.
/// The server will periodically spawn/grow water puddles on open tiles near connected players while
/// this weather is running and <see cref="SpawnPuddles"/> is true.
/// </summary>
[RegisterComponent]
public sealed partial class WeatherPuddleComponent : Component
{
    /// <summary>
    /// If true, the server will periodically spawn/grow water puddles on open tiles near connected players.
    /// </summary>
    [DataField]
    public bool SpawnPuddles = false;

    /// <summary>
    /// Prototype ID of the reagent deposited by rain. Swap for acid rain, etc.
    /// </summary>
    [DataField]
    public ProtoId<ReagentPrototype> PuddleReagent = "Water";

    /// <summary>
    /// Volume (reagent units) added to a tile's puddle each interval. Keep well below <see cref="PuddleMaxVolume"/>.
    /// </summary>
    [DataField]
    public float PuddleAmountPerInterval = 3f;

    /// <summary>
    /// Seconds between each rain-puddle spawning pass.
    /// </summary>
    [DataField]
    public float PuddleInterval = 30f;

    /// <summary>
    /// Maximum puddle volume (units) before a tile is treated as "full" and skipped.
    /// Must stay strictly below the fluid spreader overflow (20 u) so interiors do not flood.
    /// </summary>
    [DataField]
    public float PuddleMaxVolume = 15f;

    /// <summary>
    /// World-space radius (in tiles) around each player used when collecting tiles to consider for puddle spawning.
    /// </summary>
    [DataField]
    public float PuddleViewportRadius = 15f;

    /// <summary>
    /// Per-tile probability that a puddle is spawned or grown each interval.
    /// </summary>
    [DataField]
    public float PuddleChance = 0.25f;

    /// <summary>
    /// If true, rain gradually washes away non-evaporating reagents (blood, etc.) from existing puddles.
    /// </summary>
    [DataField]
    public bool WashBloodPuddles = true;

    /// <summary>
    /// Volume (reagent units) of non-evaporating reagents removed from an existing puddle per interval per tile.
    /// </summary>
    [DataField]
    public float PuddleWashAmount = 2f;
}
