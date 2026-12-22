// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.CCVar;

[CVarDefs]
public sealed class F14SurgeryCVars
{
    /// <summary>Switches the whole surgery feature. Off: no verb, no window, running steps stop.</summary>
    public static readonly CVarDef<bool> Enabled =
        CVarDef.Create("ft14.surgery.enabled", true, CVar.SERVERONLY | CVar.ARCHIVE);

    /// <summary>Whether surgeons can operate on themselves.</summary>
    public static readonly CVarDef<bool> SelfSurgery =
        CVarDef.Create("ft14.surgery.self", false, CVar.SERVERONLY | CVar.ARCHIVE);
}
