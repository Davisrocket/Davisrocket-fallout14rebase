// #Cythisiax Added - fork fields, moved out of Wizden's InventoryComponent.cs unchanged
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Inventory;

public sealed partial class InventoryComponent
{
    // #Cythisiax Added - control whether clothing falls back to generic (human) visuals when it has nothing mapped for this species
    /// <summary>
    /// By default, do we render generic clothing visual even if
    /// there is not a mapped visual based on species ID
    /// ie... let dog wearing clothing render clothing sprites for humans even if there isn't a dog version
    /// </summary>
    [DataField]
    public bool AllowGenericVisuals = true;

    // #Cythisiax Added - see AllowGenericVisuals
    /// <summary>
    /// Specific inventory slots we want the visuals to show for.
    /// Overrides AllowGenericVisuals if it is false.
    ///
    /// use case is if dogs can wear stuff but the visuals shouldnt show except
    /// for a few visuals like whatever goes in the head slot (hats lol)
    /// </summary>
    [DataField]
    public List<string> GenericVisualSlots = new();

    // #Cythisiax Added - F14: clothing carrying this tag is already drawn for this body, so displacement maps skip it
    // (super mutant gear tagged SuperMutantFitted on the stretched mutant body)
    [DataField, AutoNetworkedField]
    public ProtoId<Content.Shared.Tag.TagPrototype>? DisplacementSkipTag;
}
