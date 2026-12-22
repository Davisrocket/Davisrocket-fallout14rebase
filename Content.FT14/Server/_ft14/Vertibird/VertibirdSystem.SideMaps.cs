// #Cythisiax Added - lets a flying vertibird cross from Wendover's sky into a side map's sky and back
using System.Numerics;
using Content.Shared._ft14.Vertibird;
using Robust.Shared.Map;

namespace Content.Server._ft14.Vertibird;

public sealed partial class VertibirdSystem
{
    /// <summary>
    /// Pops a flying vertibird onto another sky map at this spot, with everyone and everything on board.
    /// It keeps its speed and height, and the people inside get their view of the ground below refreshed.
    /// </summary>
    public void MoveToSkyMap(EntityUid uid, VertibirdComponent vertibird, EntityUid map, Vector2 worldPosition)
    {
        _transform.SetCoordinates(uid, new EntityCoordinates(map, worldPosition));
        RefreshOccupantLowerViews(vertibird);
        Dirty(uid, vertibird);
    }
}
