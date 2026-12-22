// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.CCVar;

[CVarDefs]
public sealed class F14TargetingCVars
{
    /// <summary>
    /// Switches limb damage. Off: limbs take no damage, nothing is severed and old limb damage is ignored.
    /// Replicated so the client can hide the targeting widget.
    /// </summary>
    public static readonly CVarDef<bool> LimbDamageEnabled =
        CVarDef.Create("ft14.limb_damage.enabled", true, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);
}
