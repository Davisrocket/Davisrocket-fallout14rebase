// #Cythisiax Added - characterItemGroup prototype: a named set of traits of which at most MaxItems may be selected
// (ported from the fork's EE characterItemGroup, used for the one-accent-max speech group).
using Content.Shared.Traits;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Traits;

[Prototype]
public sealed partial class CharacterItemGroupPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// How many traits from this group a character may select.
    /// </summary>
    [DataField]
    public int MaxItems = 1;

    /// <summary>
    /// The traits that belong to this group.
    /// </summary>
    [DataField]
    public List<ProtoId<TraitPrototype>> Items = new();
}
