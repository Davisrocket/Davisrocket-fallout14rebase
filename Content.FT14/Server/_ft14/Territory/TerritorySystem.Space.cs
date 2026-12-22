// #Cythisiax Added - ported from fork (no fork counterpart; staged copy kept)
// #Cythisiax Added - flags need open ground around them. People were hiding flags in 1x1 holes and mine dead
// ends where nobody could reach them. A flag now needs 2 open tiles on every side when it goes up, and nobody
// can build walls into that square afterwards. Building around it is still fine
using System;
using System.Collections.Generic;
using Content.Shared._ft14.Territory;
using Content.Shared.Construction;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Physics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Territory;

public sealed partial class TerritorySystem
{
    [Dependency] private SharedMapSystem _map = default!;

    /// <summary>How many open tiles a flag needs on every side of it.</summary>
    public const int ClearTiles = 2;

    // which construction graphs can make something that blocks movement, so we only look it up once
    private readonly Dictionary<string, bool> _blockingGraphs = new();

    /// <summary>
    /// Null when this build is fine. Otherwise a short reason, for flags put in a cramped spot or for walls
    /// built into a flag's open square.
    /// </summary>
    public string? BuildBlockReason(ConstructionGraphPrototype graph, ConstructionGraphNode targetNode, EntityCoordinates location)
    {
        if (IsBannerRecipe(targetNode))
            return AreaClear(location) ? null : Loc.GetString("territory-banner-cramped", ("tiles", ClearTiles));

        if (GraphBlocks(graph) && NearBanner(location))
            return Loc.GetString("territory-build-near-banner", ("tiles", ClearTiles));

        return null;
    }

    // every tile around the spot has floor and nothing solid standing on it
    private bool AreaClear(EntityCoordinates location)
    {
        if (_transform.GetGrid(location) is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var center = _map.TileIndicesFor(gridUid, grid, location);
        for (var x = -ClearTiles; x <= ClearTiles; x++)
        {
            for (var y = -ClearTiles; y <= ClearTiles; y++)
            {
                var tile = center + new Vector2i(x, y);
                if (!_map.TryGetTile(grid, tile, out var floor) || floor.IsEmpty)
                    return false;

                var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
                while (anchored.MoveNext(out var uid))
                {
                    if (uid is { } solid && IsSolid(solid))
                        return false;
                }
            }
        }

        return true;
    }

    // walls, rock, windows, closed doors. Anything hard that stops people walking through
    private bool IsSolid(EntityUid uid)
    {
        if (HasComp<TerritoryBannerComponent>(uid))
            return false;

        if (!TryComp<PhysicsComponent>(uid, out var body) || !body.CanCollide || !TryComp<FixturesComponent>(uid, out var fixtures))
            return false;

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (fixture.Hard && (fixture.CollisionLayer & (int) CollisionGroup.Impassable) != 0)
                return true;
        }

        return false;
    }

    // true when any step of this graph can turn into something solid, like a girder that becomes a wall
    private bool GraphBlocks(ConstructionGraphPrototype graph)
    {
        if (_blockingGraphs.TryGetValue(graph.ID, out var cached))
            return cached;

        var blocks = false;
        var args = new GraphNodeEntityArgs(EntityManager);
        foreach (var node in graph.Nodes.Values)
        {
            // #Cythisiax Fixed - this engine has no HasComponent on prototypes so this checks with TryGetComponent instead
            if (node.Entity.GetId(null, null, args) is not { } id
                || !_prototypeManager.TryIndex<EntityPrototype>(id, out var proto)
                || proto.TryGetComponent<TerritoryBannerComponent>(out _, EntityManager.ComponentFactory)
                || !proto.TryGetComponent<FixturesComponent>(out var fixtures, EntityManager.ComponentFactory))
            {
                continue;
            }

            foreach (var fixture in fixtures.Fixtures.Values)
            {
                if (fixture.Hard && (fixture.CollisionLayer & (int) CollisionGroup.Impassable) != 0)
                {
                    blocks = true;
                    break;
                }
            }

            if (blocks)
                break;
        }

        _blockingGraphs[graph.ID] = blocks;
        return blocks;
    }

    // inside the open square of a flag that is claiming or holding ground
    private bool NearBanner(EntityCoordinates location)
    {
        var spot = _transform.ToMapCoordinates(location);
        const float reach = ClearTiles + 0.5f;

        foreach (var banner in _banners.Keys)
        {
            if (TerminatingOrDeleted(banner))
                continue;

            var pos = _transform.GetMapCoordinates(banner);
            if (pos.MapId != spot.MapId)
                continue;

            var diff = pos.Position - spot.Position;
            if (MathF.Abs(diff.X) <= reach && MathF.Abs(diff.Y) <= reach)
                return true;
        }

        return false;
    }

    // tells a faction when someone takes ground right next to their base
    private void WarnBorderedBases(MapId map, int index, string taker, string areaName)
    {
        if (!TryGetConfig(map, out var config) || index < 0 || index >= config.Regions.Count)
            return;

        var told = new HashSet<string>();
        for (var i = 0; i < config.Regions.Count; i++)
        {
            if (i == index || BaseFactionOf(map, i) is not { } home || home == taker || !told.Add(home))
                continue;

            if (Touches(config.Regions[index].Bounds, config.Regions[i].Bounds))
                TellFaction(home, Loc.GetString("territory-radio-bordered", ("faction", FactionName(taker)), ("area", areaName)));
        }
    }
}
