// #Cythisiax Added - ported from the fork's Content.Server/RandomMetadata: keeps a named pet's own name.
namespace Content.Server._ft14.RandomMetadata;

/// <summary>
/// This is used for excluding specific entities from receiving a RandomMetadata name on map init.
/// </summary>
[RegisterComponent]
public sealed partial class RandomMetadataExcludedComponent : Component { }
