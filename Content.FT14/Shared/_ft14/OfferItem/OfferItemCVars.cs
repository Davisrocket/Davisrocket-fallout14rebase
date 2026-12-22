// #Cythisiax Added - offer item cursor icon, ported from the fork (same CVar name)
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._ft14.OfferItem;

[CVarDefs]
public sealed class OfferItemCVars : CVars
{
    public static readonly CVarDef<bool> ShowIndicator =
        CVarDef.Create("hud.offer_mode_indicators_point_show", true, CVar.ARCHIVE | CVar.CLIENTONLY);
}
