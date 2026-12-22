// #Cythisiax Added - ported from fork Content.Server/Spawners/EntitySystems/TimedStorageFillSystem.cs
using Content.Server.Spawners.Components;
using Content.Server.Storage.EntitySystems;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.EntityTable.ValueSelector;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Random;

namespace Content.Server.Spawners.EntitySystems;

// TODO: On pvs enter we check to respawn loot
public sealed partial class TimedStorageFillSystem : EntitySystem
{
    [Dependency] private IRobustRandom _robustRandom = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private EntityStorageSystem _entityStorage = default!;
    [Dependency] private StorageSystem _storageSystem = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TimedStorageFillComponent, MapInitEvent>(OnStartup);
        SubscribeLocalEvent<TimedStorageFillComponent, AnchorStateChangedEvent>(OnUnanchor);
    }

    private void OnStartup(EntityUid uid, TimedStorageFillComponent component, MapInitEvent _)
    {
        FillStorage(uid, component);
        component.NextRefillTime = _robustRandom.NextFloat(component.MinimumSeconds, component.MaximumSeconds);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<TimedStorageFillComponent>();
        while (query.MoveNext(out var timedComp))
        {
            timedComp.NextRefillTime -= frameTime;

            if (timedComp.NextRefillTime < 0)
            {
                FillStorage(timedComp.Owner, timedComp);
                timedComp.NextRefillTime = frameTime + _robustRandom.NextFloat(timedComp.MinimumSeconds, timedComp.MaximumSeconds);
            }
        }
    }

    private void FillStorage(EntityUid uid, TimedStorageFillComponent component)
    {
        if (component.Contents.Count == 0)
            return;

        TryComp<StorageComponent>(uid, out var serverStorageComp);
        TryComp<EntityStorageComponent>(uid, out var entityStorageComp);

        if (entityStorageComp == null && serverStorageComp == null)
        {
            Log.Error($"TimedStorageFillComponent couldn't find any StorageComponent ({uid})");
            return;
        }

        if (serverStorageComp?.Container?.ContainedEntities.Count > 0 || entityStorageComp?.Contents.ContainedEntities.Count > 0)
            return;

        component.Table ??= BuildTable(component.Contents);

        var coordinates = Transform(uid).Coordinates;

        var spawnItems = _entityTable.GetSpawns(component.Table, _robustRandom);
        foreach (var item in spawnItems)
        {
            var ent = Spawn(item, coordinates);

            // handle depending on storage component, again this should be unified after ECS
            if (entityStorageComp != null && _entityStorage.Insert(ent, uid, entityStorageComp))
                continue;

            if (serverStorageComp != null && _storageSystem.Insert(uid, ent, out _))
                continue;

            Log.Error($"Tried to TimedStorageFill {item} inside {ToPrettyString(uid)} but can't.");
            QueueDel(ent);
        }
    }

    /// <summary>
    /// Translates the fork's EntitySpawnEntry list (prob / amount / maxAmount / orGroup) into an
    /// EntityTableSelector. Ungrouped entries roll independently. Entries sharing an orGroup become a
    /// GroupSelector that picks at most one, weighted by prob, with a NoneSelector for the remainder.
    /// </summary>
    private static EntityTableSelector BuildTable(IEnumerable<EntitySpawnEntry> contents)
    {
        var root = new AllSelector();
        var groups = new Dictionary<string, (GroupSelector Selector, float Total)>();

        foreach (var entry in contents)
        {
            if (entry.PrototypeId is not { } proto)
                continue;

            var selector = new EntSelector
            {
                Id = proto,
                Amount = MakeAmount(entry),
            };

            if (string.IsNullOrEmpty(entry.GroupId))
            {
                selector.Prob = entry.SpawnProbability;
                root.Children.Add(selector);
                continue;
            }

            selector.Weight = entry.SpawnProbability;
            if (!groups.TryGetValue(entry.GroupId, out var group))
            {
                group = (new GroupSelector(), 0f);
                root.Children.Add(group.Selector);
            }

            group.Selector.Children.Add(selector);
            groups[entry.GroupId] = (group.Selector, group.Total + entry.SpawnProbability);
        }

        foreach (var (group, total) in groups.Values)
        {
            if (total < 1f)
                group.Children.Add(new NoneSelector { Weight = 1f - total });
        }

        return root;
    }

    private static NumberSelector MakeAmount(EntitySpawnEntry entry)
    {
        return entry.MaxAmount > entry.Amount
            ? new RangeNumberSelector(new Vector2i(entry.Amount, entry.MaxAmount))
            : new ConstantNumberSelector(entry.Amount);
    }

    private void OnUnanchor(EntityUid uid, TimedStorageFillComponent component, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored)
        {
            RemCompDeferred<TimedStorageFillComponent>(uid);
        }
    }
}
