// #Cythisiax Added - Marks a map entity as a side map so the side map system can pause and wake it.
namespace Content.Server._ft14.Train;

/// <summary>
/// Put on the map entity of a loaded side map, and on each of its sky maps. Tracks when someone was last there.
/// A ground map and its skies nap and wake together, keyed by Ground.
/// </summary>
[RegisterComponent]
public sealed partial class SideMapComponent : Component
{
    [ViewVariables]
    public string Prototype = string.Empty;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool PauseWhenEmpty = true;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan Grace = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Last time a player or a train was on the map. Kept as plain game time on purpose, it should not
    /// shift while the map is paused.
    /// </summary>
    [ViewVariables]
    public TimeSpan LastBusy;

    /// <summary>
    /// The game map this side map was loaded next to.
    /// </summary>
    [ViewVariables]
    public EntityUid MainMap;

    /// <summary>
    /// The ground map of this side map. Points at itself on the ground, and at the ground on a sky map.
    /// </summary>
    [ViewVariables]
    public EntityUid Ground;

    /// <summary>
    /// The first sky map stacked above the ground, if it has one. Only set on the ground.
    /// </summary>
    [ViewVariables]
    public EntityUid? Sky;

    // #Cythisiax Added - so a thrown away random town can take its level network with it
    /// <summary>
    /// The level network made for this side map, if it has more than one level. Only set on the ground.
    /// </summary>
    [ViewVariables]
    public EntityUid? Network;
}
