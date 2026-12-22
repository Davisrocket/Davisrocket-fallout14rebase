// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Server/ZLevels/Roof/CMURoofSystem.cs @ 6b9050983c; see ATTRIBUTION.md
using Content.Server._ft14.ZLevels.Core;
using Content.Shared._ft14.ZLevels.Core;
using Content.Shared._ft14.ZLevels.Core.Components;
using Content.Shared._ft14.ZLevels.Roof;
using Content.Shared.Light.Components;

namespace Content.Server._ft14.ZLevels.Roof;

/// <inheritdoc/>
public sealed partial class CMURoofSystem : CMUSharedRoofSystem
{
    private readonly HashSet<Vector2i> _roofMap = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CMUZLevelNetworkUpdatedEvent>(OnNetworkUpdated);
    }

    private void OnNetworkUpdated(ref CMUZLevelNetworkUpdatedEvent args)
    {
        RecalculateNetworkRoofs(args.Network);
    }

    public void RecalculateNetworkRoofs(Entity<CMUZLevelsNetworkComponent> network)
    {
        _roofMap.Clear();

        var maps = ZLevel.GetOrderedNetworkMaps(network);
        for (var i = maps.Count - 1; i >= 0; i--)
        {
            var map = maps[i].Map;

            if (!GridQuery.TryComp(map, out var mapGrid))
                continue;

            var enumerator = Map.GetAllTiles(map, mapGrid);
            var roofComp = EnsureComp<RoofComponent>(map);

            while (enumerator.MoveNext(out var tileRef))
            {
                // #Cythisiax Edited - was SetRoof, which cleared the map's own authored roof bits (Wendover's roofs) on every recalculation
                SetAutoRoof((map, mapGrid, roofComp), tileRef.Value.GridIndices, _roofMap.Contains(tileRef.Value.GridIndices));

                if (!CMUZLevelOpeningCache.IsOpeningTile(tileRef.Value.Tile, TilDefMan))
                    _roofMap.Add(tileRef.Value.GridIndices);
            }
        }
    }
}
