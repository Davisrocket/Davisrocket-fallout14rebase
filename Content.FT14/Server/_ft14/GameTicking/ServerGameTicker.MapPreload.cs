// #Cythisiax Added - lets round start use the map copy MapPreloadSystem read during the lobby, falls back to the normal load
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server._ft14.Maps;
using Robust.Shared.EntitySerialization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Utility;

namespace Content.Server.GameTicking;

public sealed partial class ServerGameTicker
{
    [Dependency] private MapPreloadSystem _mapPreload = default!;

    private bool TryLoadMapPreloaded(
        ResPath path,
        DeserializationOptions options,
        Vector2 offset,
        Angle rot,
        [NotNullWhen(true)] out Entity<MapComponent>? map,
        [NotNullWhen(true)] out HashSet<Entity<MapGridComponent>>? grids)
    {
        if (_mapPreload.TryLoadMap(path, out map, out grids, options, offset, rot))
            return true;

        return _loader.TryLoadMap(path, out map, out grids, options, offset, rot);
    }

    private bool TryLoadMapWithIdPreloaded(
        MapId mapId,
        ResPath path,
        DeserializationOptions options,
        Vector2 offset,
        Angle rot,
        [NotNullWhen(true)] out Entity<MapComponent>? map,
        [NotNullWhen(true)] out HashSet<Entity<MapGridComponent>>? grids)
    {
        if (_mapPreload.TryLoadMapWithId(mapId, path, options, offset, rot, out map, out grids))
            return true;

        return _loader.TryLoadMapWithId(mapId, path, out map, out grids, options, offset, rot);
    }
}
