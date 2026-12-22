// #Cythisiax Added - what the pilot sees on screen while flying the long way over the open wastes
using Content.Shared._ft14.Train;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Vertibird;

/// <summary>
/// Sent by the server to the pilot only, a few times a second, while their vertibird crosses the open wastes.
/// Active false tells the screen to put the overlay away.
/// </summary>
[Serializable, NetSerializable]
public sealed class VertibirdFlightInfoEvent : EntityEventArgs
{
    public bool Active;

    /// <summary>
    /// The place name the trip is heading for, already in the player's words.
    /// </summary>
    public string Destination = string.Empty;

    public SideMapSide Heading;

    /// <summary>
    /// Tiles flown towards the destination so far.
    /// </summary>
    public float Flown;

    /// <summary>
    /// Tiles still to go.
    /// </summary>
    public float Left;

    /// <summary>
    /// The whole length of the trip in tiles.
    /// </summary>
    public float Total;

    /// <summary>
    /// How many more tiles back the way they came before the trip turns round. Zero or less means it is turning.
    /// </summary>
    public float TurnBackIn;
}
