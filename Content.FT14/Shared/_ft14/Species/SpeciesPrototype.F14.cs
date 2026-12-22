// #Cythisiax Added - the fork's species gates, moved out of Wizden's SpeciesPrototype.cs unchanged
using System.Linq;
using Content.Shared.Roles;
using Content.Shared.Traits;
using Robust.Shared.Prototypes;

namespace Content.Shared.Humanoid.Prototypes;

public sealed partial class SpeciesPrototype
{
    // #Cythisiax Added - fork (Misfits) species gates, ported onto Wizden's species prototype. Enforced by
    // Content.FT14 Server/_ft14/Species/SpeciesJobRestrictionSystem, JobRequirements and the lobby editor.

    /// <summary>
    ///     If true, only players whitelisted for <see cref="JobWhitelistUnlock"/> can select this species.
    /// </summary>
    [DataField]
    public bool WhitelistRequired;

    /// <summary>
    ///     If set, this species can only take jobs in this list.
    /// </summary>
    [DataField]
    public List<ProtoId<JobPrototype>>? RestrictedJobs;

    /// <summary>
    ///     Players job-whitelisted for this job have this species unlocked.
    /// </summary>
    [DataField]
    public ProtoId<JobPrototype>? JobWhitelistUnlock;

    /// <summary>
    ///     Sort order in the species dropdown; lower first, then by name.
    /// </summary>
    [DataField]
    public int Order;

    /// <summary>
    ///     If true, the antag, trait and marking tabs are hidden in the character editor for this species.
    /// </summary>
    [DataField]
    public bool RestrictedCustomization;

    /// <summary>
    ///     If set, only traits in these categories are allowed (null = all).
    /// </summary>
    [DataField]
    public List<ProtoId<TraitCategoryPrototype>>? AllowedTraitCategories;

    /// <summary>
    ///     If set, these exact traits are allowed regardless of category.
    /// </summary>
    [DataField]
    public List<ProtoId<TraitPrototype>>? AllowedTraits;

    // #Cythisiax Added - fork restricted-species trait rules. An exact trait list wins over categories; a restricted
    // species with neither allows no traits. An allowed root category also covers its subcategories.
    public bool AllowsTrait(TraitPrototype trait, IPrototypeManager protos)
    {
        if (trait.Category is { } category && protos.TryIndex(category, out var categoryProto) && categoryProto.Hidden)
            return false;

        if (AllowedTraits is { Count: > 0 })
            return AllowedTraits.Contains(trait.ID);

        if (AllowedTraitCategories is { Count: > 0 })
        {
            if (trait.Category is not { } cat)
                return false;

            // an allowed root category also allows its subcategories
            return AllowedTraitCategories.Any(allowed => allowed == cat
                || protos.TryIndex(allowed, out var proto) && proto.SubCategories.Contains(cat));
        }

        return !RestrictedCustomization;
    }

    // #Cythisiax Added - the traits tab shows unless the species is restricted and allows no traits
    public bool ShowsTraits => !RestrictedCustomization || AllowedTraits is { Count: > 0 } || AllowedTraitCategories is { Count: > 0 };
}
