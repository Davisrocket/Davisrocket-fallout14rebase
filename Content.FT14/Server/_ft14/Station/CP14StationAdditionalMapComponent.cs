// #Cythisiax Added - fork's CP14 (CrystallEdge, MIT) extra-map loader: Mercer Island loads its sewers this way
using Robust.Shared.Utility;

namespace Content.Server._ft14.Station;

/// <summary>
/// Loads additional maps from the list at the start of the round and adds their grids to the station.
/// </summary>
[RegisterComponent, Access(typeof(CP14StationAdditionalMapSystem))]
public sealed partial class CP14StationAdditionalMapComponent : Component
{
    /// <summary>
    /// Map paths to load, each on a new map.
    /// </summary>
    [DataField]
    public List<ResPath> MapPaths = new();
}
