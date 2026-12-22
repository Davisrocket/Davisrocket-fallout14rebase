using Robust.Shared.GameObjects;

// #Cythisiax Added - lets other systems react when a tribal hunt is won
namespace Content.Server._ft14.TribalHunt;

/// <summary>
/// Raised on broadcast when a tribal hunt is won.
/// </summary>
public sealed class TribalHuntCompletedEvent : EntityEventArgs
{
    /// <summary>
    /// True when the prey came from a legendary pool.
    /// </summary>
    public readonly bool Legendary;

    /// <summary>
    /// The living joined hunters. Never includes the Tree of Life.
    /// </summary>
    public readonly IReadOnlyCollection<EntityUid> Hunters;

    public TribalHuntCompletedEvent(bool legendary, IReadOnlyCollection<EntityUid> hunters)
    {
        Legendary = legendary;
        Hunters = hunters;
    }
}
