// #Cythisiax Added - z-level tile flags, same fields CMU adds to ContentTileDefinition
// (ColonialMarines14 @ 6b9050983c; see ATTRIBUTION.md). A partial so the Wizden prototype file stays untouched.
namespace Content.Shared.Maps;

public sealed partial class ContentTileDefinition
{
    /// <summary>
    /// The level below shows through this tile (glass floor, grate, open-air). Treated as an opening by z-levels.
    /// </summary>
    [DataField("transparent")]
    public bool Transparent;

    /// <summary>
    /// Nothing to stand on: bodies fall through this tile as if it were empty.
    /// </summary>
    [DataField("cmuFallThrough")]
    public bool CMUFallThrough;

    /// <summary>
    /// Renders see-through but blocks looking up and the sky (for see-through roofs).
    /// </summary>
    [DataField("cmuBlocksLookUp")]
    public bool CMUBlocksLookUp;
}
