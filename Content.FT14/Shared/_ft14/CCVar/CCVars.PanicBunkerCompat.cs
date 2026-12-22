// #Cythisiax Added - fork compat CVar: the fork configured the panic bunker playtime in hours.
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Fork-compat: minimum overall playtime in hours. When above 0 it sets game.panic_bunker.min_overall_minutes to hours * 60.
    /// </summary>
    public static readonly CVarDef<int> PanicBunkerMinOverallHours =
        CVarDef.Create("game.panic_bunker.min_overall_hours", 0, CVar.SERVERONLY);
}
