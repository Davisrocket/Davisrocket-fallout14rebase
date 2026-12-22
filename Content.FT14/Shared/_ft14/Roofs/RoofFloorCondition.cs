using Content.Shared.Construction;
using Content.Shared.Construction.Conditions;
using Content.Shared.Maps;
using Robust.Shared.Map;

namespace Content.Shared._ft14.Roofs;

[DataDefinition]
public sealed partial class RoofFloorCondition : IConstructionCondition
{
    public bool Condition(EntityUid user, EntityCoordinates location, Direction direction)
    {
        var entities = IoCManager.Resolve<IEntityManager>();
        var turf = entities.System<TurfSystem>();

        // #Cythisiax Edited - Wizden moved the tile helpers into TurfSystem
        if (turf.GetTileRef(location) is not { } tile || turf.IsSpace(tile) || turf.GetContentTileDefinition(tile).IsSubFloor)
            return false;

        var roofs = new HashSet<Entity<ConstructedRoofComponent>>();
        entities.System<EntityLookupSystem>().GetLocalEntitiesIntersecting(tile.GridUid, tile.GridIndices, roofs);
        return roofs.Count == 0;
    }

    public ConstructionGuideEntry GenerateGuideEntry() => new()
    {
        Localization = "construction-roof-needs-floor"
    };
}
