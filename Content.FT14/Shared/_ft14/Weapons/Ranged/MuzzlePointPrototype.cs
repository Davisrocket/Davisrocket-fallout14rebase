// Misfits - barrel tip positions for gun in-hand sprites, so muzzle flashes come out the end of the barrel.
// The data file is made by Tools/_Misfits/gen_muzzle_points.py, one prototype per RSI folder.
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Weapons.Ranged;

/// <summary>
/// Barrel tip spots for one RSI. The id is the RSI path under Textures without the .rsi ending, for example
/// Objects/Weapons/Guns/Pistols/mk58 // #Cythisiax Fixed - prototype ids cannot hold dots
/// </summary>
[Prototype("muzzlePointTable")]
public sealed partial class MuzzlePointPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Gun prototypes that use this sprite, so the server can find the table without seeing sprites.
    /// </summary>
    [DataField("guns")]
    public List<string> Guns = new();

    /// <summary>
    /// In-hand state name to 12 numbers. Four facings in RSI order S N E W, three numbers each
    /// x and y in tiles from sprite centre on screen (+y is up) and dx, the way the barrel points (+1 east, -1 west).
    /// </summary>
    [DataField("points")]
    public Dictionary<string, List<float>> Points = new();

    // #Cythisiax Added - the plain item sprite, drawn turned toward the mouse while aiming
    /// <summary>
    /// Item sprite state used for the aim pose.
    /// </summary>
    [DataField("iconState")]
    public string? IconState;

    /// <summary>
    /// Six numbers, barrel angle in the art in degrees (0 right, 45 up right), then barrel tip x y and grip x y,
    /// all in tiles from the sprite centre with +y up, then how big to draw it so it matches the in hand art.
    /// </summary>
    [DataField("icon")]
    public List<float> Icon = new();

    // #Cythisiax Fixed - some guns draw the aim pose from another rsi, this names it without the .rsi ending
    [DataField("iconRsi")]
    public string? IconRsi;
}
