// #Cythisiax Added - The fork's loadout entries on Wizden loadouts. Wizden's `loadout` prototype with the same id
// holds the lobby side (group, points, who may pick it, preview); this holds the gear and how it goes on, which
// Wizden's fixed-slot equipment can't express: each item finds its own slot when the player spawns, an exclusive
// pick replaces what the role wears there, anything that can't be worn goes in a bag, a hand or stays at their feet.
// Written by Tools/f14port/loadouts.py from the fork's EE loadouts.
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Loadouts;

[Prototype]
public sealed partial class F14LoadoutGearPrototype : IPrototype
{
    /// <summary>Same id as the Wizden loadout it belongs to.</summary>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>Spawned in order; each one is worn in the first slot that takes it.</summary>
    [DataField(required: true)]
    public List<EntProtoId> Items = new();

    /// <summary>Replaces what the role already wears in that slot instead of going in the bag.</summary>
    [DataField]
    public bool Exclusive;

    /// <summary>The fork let players rename / re-describe / tint the item; kept for the profile columns port.</summary>
    [DataField]
    public bool CustomName = true;

    [DataField]
    public bool CustomDescription = true;

    [DataField]
    public bool CustomColorTint;

    [DataField]
    public bool CanBeHeirloom;

    /// <summary>The fork's loadout functions (filed storage, make follower, delete helmet).</summary>
    [DataField]
    public List<F14LoadoutFunction> Functions = new();
}
