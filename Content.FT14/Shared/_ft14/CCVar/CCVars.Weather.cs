// #Cythisiax Added - fork port (Fallout14 weather CVars, from fork CCVars.Server.cs AutoWeather).
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// If enabled, weather rolls automatically (map weather pools, and the random weather roll once it is ported).
    /// </summary>
    public static readonly CVarDef<bool> AutoWeather =
        CVarDef.Create("weather.auto", true, CVar.SERVERONLY);
}
