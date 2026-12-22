// #Cythisiax Added - ported from fork (replaces BorgHands). Hand ids are "<BaseHandName>-<n>", default "hand-0", "hand-1".
namespace Content.Shared._ft14.Silicons;

/// <summary>
/// Gives an entity a fixed number of persistent hand slots on MapInit.
/// This lets simple mobs (pets, animals, robots) have hands without a body part system.
/// For borgs these slots remain present regardless of which module (if any) is selected.
/// </summary>
[RegisterComponent]
public sealed partial class SimpleHandsComponent : Component
{
    [DataField]
    public int HandCount = 2;

    /// <summary>
    /// Id for the hand. A number is appended, e.g. "hand-0".
    /// </summary>
    [DataField]
    public string BaseHandName = "hand";
}
