// #Cythisiax Added - expedition entrance, radio tower, water plant, tribal hunt and tribe critical markers, ported from fork
// Content.Server/_Misfits/WastelandMap/WastelandMapSystem.cs now that those features are in the rebase
using System.Numerics;
using Content.Server._ft14.TreeOfLife;
using Content.Server._ft14.TribalHunt;
using Content.Server._ft14.WaterPlant;
using Content.Shared._ft14.Expeditions;
using Content.Shared._ft14.Radio;
using Content.Shared._ft14.TreeOfLife;
using Content.Shared._ft14.TribalHunt;
using Content.Shared._ft14.WastelandMap;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;

namespace Content.Server._ft14.WastelandMap;

public sealed partial class WastelandMapSystem
{
    /// <summary>
    /// Tiles kept free along the map picture's edge, so a landmark placed beside a rock or stump is still on it.
    /// </summary>
    private const float MapEdgeMargin = 2f;

    [Dependency] private WaterPurifierSystem _waterPlant = default!;

    /// <summary>
    /// Whether a spot is inside the tactical map picture. The ground can reach past it, and nothing out there gets a marker.
    /// Maps without a fixed picture always say yes.
    /// </summary>
    public bool IsOnTacticalMap(string gameMapId, Vector2 position)
    {
        if (!_prototypeManager.TryIndex<WastelandMapConfigPrototype>(gameMapId, out var config) || config.WorldBounds == default)
            return true;

        return config.WorldBounds.Enlarged(-MapEdgeMargin).Contains(position);
    }

    /// <summary>
    /// Marks every expedition entrance that can actually be used.
    /// </summary>
    private void AppendExpeditionEntranceBlips(List<WastelandMapTrackedBlip> buffer, MapId mapId, Box2 bounds)
    {
        var query = EntityQueryEnumerator<N14ExpeditionBoardComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var entrance, out var xform))
        {
            if (entrance.DirectLaunch)
                AppendLandmark(buffer, uid, xform, mapId, bounds, Loc.GetString("n14-expedition-entrance-map-label"), WastelandMapTrackedBlipKind.ExpeditionEntrance);
        }
    }

    private void AppendRadioTowerBlips(List<WastelandMapTrackedBlip> buffer, MapId mapId, Box2 bounds)
    {
        var query = EntityQueryEnumerator<RadioTowerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var tower, out var xform))
        {
            var label = Loc.GetString(tower.Activated ? "n14-radio-tower-map-label-online" : "n14-radio-tower-map-label-offline");
            var kind = tower.Activated ? WastelandMapTrackedBlipKind.RadioTowerOnline : WastelandMapTrackedBlipKind.RadioTowerOffline;
            AppendLandmark(buffer, uid, xform, mapId, bounds, label, kind);
        }
    }

    private void AppendWaterPlantBlips(List<WastelandMapTrackedBlip> buffer, MapId mapId, Box2 bounds)
    {
        if (_waterPlant.Marker is not { } marker || marker.MapId != mapId || !bounds.Contains(marker.Position))
            return;

        var online = _waterPlant.IsMarkerRunning();
        buffer.Add(new WastelandMapTrackedBlip(
            marker.Position.X,
            marker.Position.Y,
            Loc.GetString(online ? "n14-water-plant-map-label-online" : "n14-water-plant-map-label-offline"),
            online ? WastelandMapTrackedBlipKind.WaterPlantOnline : WastelandMapTrackedBlipKind.WaterPlantOffline));
    }

    private void AppendTribalHuntTargetBlips(List<WastelandMapTrackedBlip> buffer, MapId mapId, Box2 bounds)
    {
        var legendaryQuery = EntityQueryEnumerator<LegendaryCreatureComponent, TransformComponent>();
        while (legendaryQuery.MoveNext(out var uid, out var legendary, out var xform))
        {
            if (!legendary.RevealLocation)
                continue;

            var label = string.IsNullOrWhiteSpace(legendary.CreatureName) ? "Legendary Target" : $"Legendary {legendary.CreatureName}";
            AppendLandmark(buffer, uid, xform, mapId, bounds, label, WastelandMapTrackedBlipKind.TribalHuntTarget);
        }

        var minorQuery = EntityQueryEnumerator<MinorHuntCreatureComponent, TransformComponent>();
        while (minorQuery.MoveNext(out var uid, out var minor, out var xform))
        {
            if (!minor.RevealLocation)
                continue;

            var label = string.IsNullOrWhiteSpace(minor.CreatureName) ? "Minor Hunt Target" : $"Minor {minor.CreatureName}";
            AppendLandmark(buffer, uid, xform, mapId, bounds, label, WastelandMapTrackedBlipKind.TribalHuntTarget);
        }
    }

    /// <summary>
    /// Shows critical tribe members on the tribe map while the Returning rite is active.
    /// </summary>
    private void AppendTribeCriticalBlips(List<WastelandMapTrackedBlip> buffer, MapId mapId, Box2 bounds)
    {
        var returning = false;
        var ritesQuery = EntityQueryEnumerator<TreeOfLifeRitesComponent>();
        while (ritesQuery.MoveNext(out _, out var rites))
        {
            returning |= rites.ActiveRite == TreeOfLifeRite.Returning;
        }

        if (!returning)
            return;

        var query = EntityQueryEnumerator<TreeOfLifeReturningMarkerComponent, MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var mobState, out var xform))
        {
            if (_mobState.IsCritical(uid, mobState))
                AppendLandmark(buffer, uid, xform, mapId, bounds, Name(uid), WastelandMapTrackedBlipKind.TribeCritical);
        }
    }

    private void AppendLandmark(
        List<WastelandMapTrackedBlip> buffer,
        EntityUid uid,
        TransformComponent xform,
        MapId mapId,
        Box2 bounds,
        string label,
        WastelandMapTrackedBlipKind kind)
    {
        var coordinates = _transform.GetMapCoordinates(uid, xform);
        if (coordinates.MapId != mapId || !bounds.Contains(coordinates.Position))
            return;

        buffer.Add(new WastelandMapTrackedBlip(coordinates.Position.X, coordinates.Position.Y, label, kind));
    }
}
