// #Cythisiax Added - the storage-aware table fill, moved out of Wizden's ContainerFillSystem.cs
using System.Linq;
using Content.Shared.Item;
using Content.Shared.Storage;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.Containers;

public sealed partial class ContainerFillSystem
{
    private List<EntityUid> SpawnTableFill(Entity<EntityTableContainerFillComponent> ent,
        List<EntProtoId> spawns,
        EntityCoordinates coords)
    {
        // #Cythisiax Edited - spawn first and order by real item shape area, biggest first, as the fork's StorageFill did
        // (the size-prototype compare mis-orders items with a custom shape, so shelves and boxes ejected their fill)
        var spawned = new List<EntityUid>(spawns.Count);
        foreach (var proto in spawns)
        {
            spawned.Add(Spawn(proto, coords));
        }

        if (ent.Comp.Sort)
        {
            spawned = spawned
                .OrderByDescending(e => TryComp<ItemComponent>(e, out var itemComp)
                    ? _itemSys.GetItemShape(itemComp).GetArea()
                    : 0)
                .ToList();
        }

        return spawned;
    }

    private bool InsertTableFill(Entity<EntityTableContainerFillComponent> ent,
        EntityUid spawn,
        BaseContainer container,
        TransformComponent xform)
    {
        // #Cythisiax Edited - into a storage's own container the fill goes through the storage system, like
        // the fork's StorageFill did: a stack merges into the one already there (1-99 caps fill one cell, not 99)
        return TryComp<StorageComponent>(ent, out var storage) && storage.Container == container
            ? _storage.Insert(ent, spawn, out _, storageComp: storage, playSound: false)
            : _containerSystem.Insert(spawn, container, containerXform: xform);
    }
}
