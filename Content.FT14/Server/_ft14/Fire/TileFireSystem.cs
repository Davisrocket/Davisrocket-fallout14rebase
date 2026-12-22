using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Chemistry.Components;
using Content.Shared._ft14.Fire;
// #Cythisiax Edited - Wizden flammable/damage APIs (shared FlammableSystem, Entity<> overloads)
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.Alert;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage;

namespace Content.Server._ft14.Fire;

public sealed partial class TileFireSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private TurfSystem _turf = default!; // #Cythisiax Added
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private static readonly ProtoId<ReagentPrototype> WaterReagent = "Water";
    private static readonly ProtoId<DamageTypePrototype> HeatDamage = "Heat";

    private EntityQuery<FlammableComponent> _flammableQuery;
    private EntityQuery<InventoryComponent> _inventoryQuery;
    private EntityQuery<SolutionManagerComponent> _solutionManagerQuery;
    private EntityQuery<VaporComponent> _vaporQuery;

    public override void Initialize()
    {
        _flammableQuery = GetEntityQuery<FlammableComponent>();
        _inventoryQuery = GetEntityQuery<InventoryComponent>();
        _solutionManagerQuery = GetEntityQuery<SolutionManagerComponent>();
        _vaporQuery = GetEntityQuery<VaporComponent>();

        SubscribeLocalEvent<TileFireComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<TileFireComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.SpawnedAt = _timing.CurTime;
        Dirty(ent);
        UpdateVisualStage(ent);
    }

    private void TryExtinguishFromVapor(Entity<TileFireComponent> fire, EntityUid vapor)
    {
        if (!_solutionManagerQuery.TryComp(vapor, out var manager))
            return;

        foreach (var (_, solution) in _solution.EnumerateSolutions((vapor, manager)))
        {
            if (!solution.Comp.Solution.ContainsPrototype(WaterReagent))
                continue;

            if (fire.Comp.ExtinguishInstantly)
            {
                QueueDel(fire);
                return;
            }

            fire.Comp.Duration -= TimeSpan.FromSeconds(fire.Comp.VaporExtinguishSeconds);
            Dirty(fire);
            UpdateVisualStage(fire);
            return;
        }
    }

    private void UpdateVisualStage(Entity<TileFireComponent> fire)
    {
        var elapsed = _timing.CurTime - fire.Comp.SpawnedAt;
        var remaining = fire.Comp.Duration - elapsed;

        if (remaining <= TimeSpan.Zero)
            return;

        var visual = TileFireVisuals.Three;
        if (elapsed < fire.Comp.BigFireDuration)
            visual = TileFireVisuals.Four;
        else if (remaining <= fire.Comp.Duration * 0.33f)
            visual = TileFireVisuals.One;
        else if (remaining <= fire.Comp.Duration * 0.66f)
            visual = TileFireVisuals.Two;

        _appearance.SetData(fire, TileFireLayers.Base, visual);
    }

    private void ProcessTouch(Entity<TileFireComponent> fire, EntityUid target)
    {
        var touch = EnsureComp<TileFireTouchComponent>(target);
        if (_timing.CurTime < touch.NextTouchAt)
            return;

        touch.NextTouchAt = _timing.CurTime + fire.Comp.TouchCooldown;

        if (_flammableQuery.TryComp(target, out var flammable))
        {
            _flammable.AdjustFireStacks((target, flammable), fire.Comp.FireStacks);
            _flammable.Ignite((target, flammable), fire.Owner);
        }

        if (fire.Comp.StandingDamage <= 0)
            return;

        var damage = fire.Comp.StandingDamage;
        if (_flammableQuery.TryComp(target, out var burnable) /* #Cythisiax Edited - Wizden has no IgnoreFireProtection (fork default false) */)
        {
            var ev = new GetFireProtectionEvent();
            RaiseLocalEvent(target, ref ev);

            if (_inventoryQuery.TryComp(target, out var inventory))
                _inventory.RelayEvent((target, inventory), ref ev);

            damage *= ev.Multiplier;
        }

        if (damage <= 0)
            return;

        var spec = new DamageSpecifier(_prototype.Index(HeatDamage), damage);
        _damageable.TryChangeDamage(target, spec, interruptsDoAfters: false);
    }

    // #Cythisiax Fixed - tile scans on a 0.25s accumulator instead of every tick (touch cooldown is 1s anyway)
    private const float ScanInterval = 0.25f;
    private float _scanAccumulator;

    public override void Update(float frameTime)
    {
        _scanAccumulator += frameTime;
        var scan = _scanAccumulator >= ScanInterval;
        if (scan)
            _scanAccumulator = 0f;

        var query = EntityQueryEnumerator<TileFireComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var fire, out var xform))
        {
            var elapsed = _timing.CurTime - fire.SpawnedAt;
            if (elapsed >= fire.Duration)
            {
                QueueDel(uid);
                continue;
            }

            UpdateVisualStage((uid, fire));

            if (!scan)
                continue;

            foreach (var entity in EntitiesInTile(xform.Coordinates, LookupFlags.Dynamic)) // #Cythisiax Edited
            {
                if (entity == uid)
                    continue;

                if (_vaporQuery.HasComp(entity))
                {
                    TryExtinguishFromVapor((uid, fire), entity);
                    continue;
                }

                ProcessTouch((uid, fire), entity);
            }
        }
    }

    // #Cythisiax Added - EE had an EntityCoordinates.GetEntitiesInTile extension; Wizden looks up by TileRef
    private IEnumerable<EntityUid> EntitiesInTile(EntityCoordinates coords, LookupFlags flags)
    {
        return _turf.TryGetTileRef(coords, out var tile)
            ? _lookup.GetEntitiesInTile(tile.Value, flags)
            : Array.Empty<EntityUid>();
    }
}
