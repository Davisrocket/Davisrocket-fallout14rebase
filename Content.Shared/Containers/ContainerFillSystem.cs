using Content.Shared.EntityTable;
using Content.Shared.EntityTable.Conditions;
using Content.Shared.Item;
using Content.Shared.Storage.EntitySystems; // #Cythisiax Added - storage fills insert through the storage system
using Robust.Shared.Containers;
using Robust.Shared.Map;
using System.Linq;
using System.Numerics;

namespace Content.Shared.Containers;

public sealed partial class ContainerFillSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _containerSystem = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedItemSystem _itemSys = default!;
    [Dependency] private SharedStorageSystem _storage = default!; // #Cythisiax Added

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ContainerFillComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<EntityTableContainerFillComponent, MapInitEvent>(OnTableMapInit);
    }

    private void OnMapInit(EntityUid uid, ContainerFillComponent component, MapInitEvent args)
    {
        if (!TryComp(uid, out ContainerManagerComponent? containerComp))
            return;

        var xform = Transform(uid);

        if (!_transform.TryGetMapOrGridCoordinates(uid, out var coords, xform))
            return;

        foreach (var (containerId, prototypes) in component.Containers)
        {
            if (!_containerSystem.TryGetContainer(uid, containerId, out var container, containerComp))
            {
                Log.Error($"Entity {ToPrettyString(uid)} with a {nameof(ContainerFillComponent)} is missing a container ({containerId}).");
                continue;
            }

            // #Cythisiax Fixed - a container saved with items is not filled again, but lockers and crates still are,
            // as the fork's StorageFill did (the map's vault lockers hold a few things and take the fill on top)
            if (container.ContainedEntities.Count > 0 && containerId != SharedEntityStorageSystem.ContainerName)
                continue;

            foreach (var proto in prototypes)
            {
                var ent = Spawn(proto, coords.Value);
                if (!_containerSystem.Insert(ent, container, containerXform: xform))
                {
                    var alreadyContained = container.ContainedEntities.Count > 0 ? string.Join("\n", container.ContainedEntities.Select(e => $"\t - {ToPrettyString(e)}")) : "< empty >";
                    Log.Error($"Entity {ToPrettyString(uid)} with a {nameof(ContainerFillComponent)} failed to insert an entity: {ToPrettyString(ent)}.\nCurrent contents:\n{alreadyContained}");
                    break;
                }
            }
        }
    }

    private void OnTableMapInit(Entity<EntityTableContainerFillComponent> ent, ref MapInitEvent args)
    {
        // #Cythisiax Added - skip automatic fill when a prototype rolls the table on demand
        if (!ent.Comp.FillOnMapInit)
            return;

        if (!TryComp(ent, out ContainerManagerComponent? containerComp))
            return;

        if (TerminatingOrDeleted(ent) || !Exists(ent))
            return;

        var xform = Transform(ent);
        var coords = new EntityCoordinates(ent, Vector2.Zero);

        foreach (var (containerId, table) in ent.Comp.Containers)
        {
            if (!_containerSystem.TryGetContainer(ent, containerId, out var container, containerComp))
            {
                Log.Error($"Entity {ToPrettyString(ent)} with a {nameof(EntityTableContainerFillComponent)} is missing a container ({containerId}).");
                continue;
            }

            // #Cythisiax Fixed - as the fork's StorageFill: a storage that already holds items (saved in the map) is not
            // filled again (the fill fails to insert), lockers and crates take the fill on top of their saved items
            if (container.ContainedEntities.Count > 0 && containerId != SharedEntityStorageSystem.ContainerName)
                continue;

            EntityTableContext? ctx = null;
            if (ent.Comp.ContextContainers)
            {
                // Pass in the container being filled so conditions can look at it
                ctx = new EntityTableContext
                {
                    { EmptyContainerCondition.ContainerContextKey, container },
                };
            }

            var spawns = _entityTable.GetSpawns(table, ctx: ctx).ToList();

            var spawned = SpawnTableFill(ent, spawns, coords); // #Cythisiax Edited - spawn first, biggest shape first, in ContainerFillSystem.F14.cs

            foreach (var spawn in spawned)
            {
                var inserted = InsertTableFill(ent, spawn, container, xform); // #Cythisiax Edited - storage-aware insert, in ContainerFillSystem.F14.cs
                if (!inserted)
                {
                    var alreadyContained = container.ContainedEntities.Count > 0 ? string.Join("\n", container.ContainedEntities.Select(e => $"\t - {ToPrettyString(e)}")) : "< empty >";
                    Log.Error($"Entity {ToPrettyString(ent)} with a {nameof(EntityTableContainerFillComponent)} failed to insert an entity: {ToPrettyString(spawn)}.\nCurrent contents:\n{alreadyContained}");
                    _transform.AttachToGridOrMap(spawn);
                    continue; // #Cythisiax Edited - keep trying the smaller items, none of them is left parented to the container
                }
            }
        }
    }
}
