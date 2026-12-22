using Content.Server.Shuttles.Systems;
using Content.Shared.Atmos.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Events;

namespace Content.Server.Atmos.EntitySystems;

/// <summary>
/// Handles automatically adding a grid atmosphere to grids that become large enough, allowing players to build shuttles
/// with a sealed atmosphere from scratch.
/// </summary>
public sealed partial class AutomaticAtmosSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MapGridComponent, MassDataChangedEvent>(OnMassDataChanged);
    }

    private void OnMassDataChanged(Entity<MapGridComponent> ent, ref MassDataChangedEvent ev)
    {
        if (_atmosphereSystem.HasAtmosphere(ent))
            return;

        // #Cythisiax Added - grids on a planet map (breathable MapAtmosphere) breathe the map air. Without this the
        // mass change at map load gives the whole surface grid an empty grid atmosphere, so every tile is vacuum.
        if (IsOnBreathableMap(ent))
            return;

        // We can't actually count how many tiles there are efficiently, so instead estimate with the mass.
        if (ev.NewMass / ShuttleSystem.TileDensityMultiplier >= 7.0f)
        {
            AddComp<GridAtmosphereComponent>(ent);
            Log.Info($"Giving grid {ent} GridAtmosphereComponent.");
        }

        // It's not super important to remove it should the grid become too small again.
        // If explosions ever gain the ability to outright shatter grids, do rethink this.

        return;
    }

    // #Cythisiax Added - true when the grid or its map has a non-space MapAtmosphere
    private bool IsOnBreathableMap(Entity<MapGridComponent> ent)
    {
        if (TryComp<MapAtmosphereComponent>(ent, out var gridAtmos) && !gridAtmos.Space)
            return true;

        var mapUid = Transform(ent).MapUid;
        return mapUid != null
               && TryComp<MapAtmosphereComponent>(mapUid, out var mapAtmos)
               && !mapAtmos.Space;
    }
}
