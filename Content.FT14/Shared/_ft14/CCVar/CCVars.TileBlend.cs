// #Cythisiax Added - client only settings for the terrain tile seam blend overlay
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Turns the floor tile seam blend overlay on or off live on the client.
    /// </summary>
    public static readonly CVarDef<bool> TileBlendEnabled =
        CVarDef.Create("ft14.tile_blend_enabled", true, CVar.CLIENTONLY);

    /// <summary>
    /// How far blended terrain edges reach across a neighbor tile in 32 pixel art units.
    /// </summary>
    public static readonly CVarDef<float> TileBlendWidth =
        CVarDef.Create("ft14.tile_blend_width", 6.0f, CVar.CLIENTONLY);

    /// <summary>
    /// Edge rim softness from crisp cutout at 0 to softer fade at 1.
    /// </summary>
    public static readonly CVarDef<float> TileBlendSoftness =
        CVarDef.Create("ft14.tile_blend_softness", 0.35f, CVar.CLIENTONLY);
}
