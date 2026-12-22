using Robust.Shared.Prototypes;

namespace Content.Shared.Traits;

/// <summary>
/// Traits category with general settings. Allows you to limit the number of taken traits in one category
/// </summary>
[Prototype]
public sealed partial class TraitCategoryPrototype : IPrototype
{
    public const string Default = "Default";

    [ViewVariables]
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    ///     Name of the trait category displayed in the UI
    /// </summary>
    [DataField]
    public LocId Name { get; private set; } = string.Empty;

    /// <summary>
    ///     The maximum number of traits that can be taken in this category.
    /// </summary>
    [DataField]
    public int? MaxTraitPoints;

    // #Cythisiax Added - fork category tree: a root category groups its subcategories (Pets -> PetsSmall/Medium/Large)
    [DataField]
    public bool Root;

    [DataField]
    public List<ProtoId<TraitCategoryPrototype>> SubCategories = new();

    // #Cythisiax Added - nobody can pick the traits of a hidden category, and saved characters lose them on load
    [DataField]
    public bool Hidden;
}
