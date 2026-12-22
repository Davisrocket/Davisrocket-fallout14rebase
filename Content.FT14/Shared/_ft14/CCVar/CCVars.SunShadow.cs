// #Cythisiax Added - client only controls for the East to West sun shadow overlay
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Turns the directional sun shadow overlay on or off live on the client.
    /// </summary>
    public static readonly CVarDef<bool> SunShadowsEnabled =
        CVarDef.Create("ft14.sun_shadows_enabled", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Scales how dark sun and moon shadows appear on the outdoor floor.
    /// </summary>
    public static readonly CVarDef<float> SunShadowsStrength =
        CVarDef.Create("ft14.sun_shadows_strength", 1.0f, CVar.CLIENTONLY);

    /// <summary>
    /// Local preview time between 0 and 1, negative follows the live map clock.
    /// </summary>
    public static readonly CVarDef<float> SunShadowsTimeOverride =
        CVarDef.Create("ft14.sun_shadows_time_override", -1.0f, CVar.CLIENTONLY);

    /// <summary>
    /// Test view for the sun shadows, 0 is off, 1 colours the floor yellow for sunlit, red for no sun and blue for walls,
    /// 2 paints the shadows solid black.
    /// </summary>
    public static readonly CVarDef<int> SunShadowsDebug =
        CVarDef.Create("ft14.sun_shadows_debug", 0, CVar.CLIENTONLY);
}
