using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Preferences.Loadouts;

/// <summary>
/// Specifies the selected prototype and custom data for a loadout.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class Loadout : IEquatable<Loadout>
{
    [DataField]
    public ProtoId<LoadoutPrototype> Prototype;

    // #Cythisiax Added - custom name, description and tint (#RRGGBBAA) of the item, null for the normal ones (issue 89)
    [DataField]
    public string? CustomName;

    [DataField]
    public string? CustomDescription;

    [DataField]
    public string? CustomColorTint;

    // #Cythisiax Added - picks are editable now, so copies of a role need their own
    public Loadout Clone()
    {
        return new Loadout
        {
            Prototype = Prototype,
            CustomName = CustomName,
            CustomDescription = CustomDescription,
            CustomColorTint = CustomColorTint,
        };
    }

    public bool Equals(Loadout? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        // #Cythisiax Edited - the custom name, description and tint count too
        return Prototype.Equals(other.Prototype)
            && CustomName == other.CustomName
            && CustomDescription == other.CustomDescription
            && CustomColorTint == other.CustomColorTint;
    }

    public override bool Equals(object? obj)
    {
        return ReferenceEquals(this, obj) || obj is Loadout other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Prototype, CustomName, CustomDescription, CustomColorTint); // #Cythisiax Edited
    }
}
