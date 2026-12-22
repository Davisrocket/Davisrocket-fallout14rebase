// #Cythisiax Added - robot slot roles choose a body at spawn, so their role loadout names the species it is for (issue 216)
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.Preferences.Loadouts;

public sealed partial class RoleLoadoutPrototype
{
    /// <summary>
    /// If set, this role's loadout is judged as this species instead of the character's, and only C-27 bodies
    /// are handed its picks.
    /// </summary>
    [DataField]
    public ProtoId<SpeciesPrototype>? F14LoadoutSpecies;
}
