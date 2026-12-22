// #Cythisiax Added - fork's CP14 (CrystallEdge, MIT) extra-map loader on Wizden's station and map-loader APIs
using Content.Server.Station.Events;
using Content.Shared.Station.Events; // #Cythisiax Added - Wizden moved StationPostInitEvent to Content.Shared
using Content.Server.Station.Systems;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;

namespace Content.Server._ft14.Station;

public sealed partial class CP14StationAdditionalMapSystem : EntitySystem
{
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CP14StationAdditionalMapComponent, StationPostInitEvent>(OnStationPostInit);
    }

    private void OnStationPostInit(Entity<CP14StationAdditionalMapComponent> ent, ref StationPostInitEvent args)
    {
        foreach (var path in ent.Comp.MapPaths)
        {
            var options = new DeserializationOptions { InitializeMaps = true };
            if (!_mapLoader.TryLoadMap(path, out var map, out var grids, options))
            {
                Log.Error($"Failed to load additional station map {path}");
                continue;
            }

            foreach (var grid in grids)
            {
                _station.AddGridToStation(ent, grid.Owner);
            }

            Log.Info($"Loaded additional station map {path} as map {map.Value.Comp.MapId}");
        }
    }
}
