// #Cythisiax Added - the fork's extra lathe recipe fields: faction label, blueprint marker and item costs.
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared.Research.Prototypes;

public sealed partial class LatheRecipePrototype
{
    /// <summary>
    /// Departments this recipe was written for. Not enforced: whoever holds the blueprint can use it, like live.
    /// </summary>
    [DataField]
    public List<ProtoId<DepartmentPrototype>> AvailableFaction = new();

    /// <summary>
    /// Marks a recipe that a lathe only offers while a matching blueprint is in its storage.
    /// </summary>
    [DataField]
    public bool RequiresBlueprint;

    /// <summary>
    /// Items needed on top of the materials, per copy. They are taken from the lathe's storage.
    /// </summary>
    [DataField]
    public Dictionary<EntProtoId, int> Items = new();
}
