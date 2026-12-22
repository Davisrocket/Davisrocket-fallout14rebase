// #Cythisiax Added - z-level map fields for GameMapPrototype, read by CMUZLevelsSystem when a game map loads.
// Same fields as CMU's Content.Server.CMU14.Maps GameMapPrototype partial (ColonialMarines14 @ 6b9050983c);
// see ATTRIBUTION.md. Lives here as a partial so the Wizden prototype file stays untouched.

using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.Maps;

public sealed partial class GameMapPrototype
{
    /// <summary>
    /// Maps loaded above the main map. The first entry is depth 1, the next depth 2, and so on.
    /// The main map is depth 0.
    /// </summary>
    [DataField]
    public List<ResPath> MapsAbove = new();

    /// <summary>
    /// Maps loaded below the main map. The first entry is depth -1, the next depth -2, and so on.
    /// </summary>
    [DataField]
    public List<ResPath> MapsBelow = new();

    /// <summary>
    /// Components added to every map in the z-level network (the main map included).
    /// </summary>
    [DataField]
    public ComponentRegistry ZLevelsComponentOverrides = new();
}
