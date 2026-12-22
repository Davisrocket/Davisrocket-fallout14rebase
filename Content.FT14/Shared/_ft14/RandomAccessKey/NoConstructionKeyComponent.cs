// #Cythisiax Added - replaces the fork's DoorComponent.GenerateKeyOnConstruction field, which Wizden's door lacks.
namespace Content.Shared._ft14.RandomAccessKey;

/// <summary>
/// A door with this component never gets a key minted when a player builds it (curtains, for example).
/// </summary>
[RegisterComponent]
public sealed partial class NoConstructionKeyComponent : Component;
