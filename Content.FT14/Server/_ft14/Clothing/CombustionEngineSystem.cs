// #Cythisiax Edited - ported onto Wizden. Changes from the fork version:
//  - speed: Wizden has no ClothingSpeedModifierSystem.SetSpeedModifier, the engine's own modifier lives in the
//    shared CombustionEngineSpeedSystem and this system only asks it to refresh the wearer;
//  - ContainerSystem -> SharedContainerSystem, solution removal uses the Wizden RemoveReagent overloads;
//  - the two toggle verbs share one method, popups come from locale, the smoke prototype is an EntProtoId;
//  - the runaway explosion on destruction fires at once (the fork scheduled it on an entity that was already deleted).
using Content.Server.Explosion.EntitySystems;
using Content.Server.Fluids.EntitySystems;
using Content.Shared._ft14.Clothing;
using Content.Shared._ft14.PowerArmor;
using Content.Shared.Audio;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Clothing;

public sealed partial class CombustionEngineSystem : EntitySystem
{
    private static readonly EntProtoId SmokePrototype = "Smoke";

    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private CombustionEngineSpeedSystem _speed = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private DamageableSystem _damageable = default!; // #Cythisiax Fixed - TotalDamage is only readable through DamageableSystem (RA0002)

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CombustionEngineComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<CombustionEngineComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<CombustionEngineComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<CombustionEngineComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<CombustionEngineComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<CombustionEngineComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAltVerbs);

        SubscribeLocalEvent<DelayedExplosionOnBreakComponent, EntityTerminatingEvent>(OnDelayedExplosionTerminating);
        SubscribeLocalEvent<DelayedExplosionOnBreakComponent, DamageChangedEvent>(OnDelayedExplosionDamageChanged);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CombustionEngineComponent>();
        while (query.MoveNext(out var uid, out var engine))
        {
            if (!engine.EngineRunning)
                continue;

            var wearer = GetWearer(uid);
            if (wearer == null || !IsMoving(wearer.Value) || !HasUsableFuel(uid, engine))
            {
                if (wearer != null && !HasUsableFuel(uid, engine))
                    StopEngine(uid, engine, wearer.Value, true);
                continue;
            }

            var fuelToUse = engine.FuelUsePerSecond.Float() * frameTime + engine.FuelAccumulator;
            var wholeFuel = FixedPoint2.New(MathF.Floor(fuelToUse));
            engine.FuelAccumulator = fuelToUse - wholeFuel.Float();

            if (wholeFuel > FixedPoint2.Zero && !TryConsumeFuel(uid, engine, wholeFuel))
                StopEngine(uid, engine, wearer.Value, true);
        }
    }

    private void OnInit(Entity<CombustionEngineComponent> ent, ref ComponentInit args)
    {
        SetEngineState(ent, ent.Comp.EngineRunning, null); // init engine state
    }

    private void OnExamined(Entity<CombustionEngineComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange ||
            !_solution.TryGetSolution(ent.Owner, ent.Comp.FuelSolution, out _, out var fuelSolution))
            return;

        var current = fuelSolution.GetTotalPrototypeQuantity(ent.Comp.FuelReagent);
        args.PushMarkup(Loc.GetString("combustion-engine-examine-fuel", ("current", current), ("max", fuelSolution.MaxVolume))); // show fuel amount
    }

    private void OnInserted(Entity<CombustionEngineComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID is "back" or "powersystems" /* #Cythisiax Edited - the engine rides in the hidden power slot now */)
            SetEngineState(ent, false, args.Container.Owner); // engine off when equipped
    }

    private void OnRemoved(Entity<CombustionEngineComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID is "back" or "powersystems" /* #Cythisiax Edited - the engine rides in the hidden power slot now */)
            SetEngineState(ent, false, args.Container.Owner); // engine off when unequipped
    }

    /// <summary>
    /// Sets the engine on or off: networked flag, ambient hum, visuals and the wearer's speed.
    /// </summary>
    private void SetEngineState(Entity<CombustionEngineComponent> ent, bool running, EntityUid? wearer)
    {
        ent.Comp.EngineRunning = running;
        _ambient.SetAmbience(ent, running);
        _appearance.SetData(ent, CombustionEngineVisuals.Running, running);
        Dirty(ent);
        _speed.RefreshWearer(wearer);
    }

    private EntityUid? GetWearer(EntityUid uid)
    {
        if (!_inventory.TryGetContainingSlot(uid, out _) ||
            !_containers.TryGetContainingContainer(uid, out var container) ||
            !HasComp<InventoryComponent>(container.Owner))
            return null;

        return container.Owner; // find wearer via inventory
    }

    private bool IsMoving(EntityUid wearer)
    {
        return TryComp<PhysicsComponent>(wearer, out var physics) && physics.LinearVelocity.LengthSquared() > 0.01f; // check velocity
    }

    private bool HasUsableFuel(EntityUid uid, CombustionEngineComponent engine)
    {
        return _solution.TryGetSolution(uid, engine.FuelSolution, out _, out var fuelSolution) &&
            fuelSolution.GetTotalPrototypeQuantity(engine.FuelReagent) > FixedPoint2.Zero; // check fuel > 0
    }

    private bool TryConsumeFuel(EntityUid uid, CombustionEngineComponent engine, FixedPoint2 amount)
    {
        if (!_solution.TryGetSolution(uid, engine.FuelSolution, out var fuelSoln, out var fuelSolution))
            return false;

        var available = fuelSolution.GetTotalPrototypeQuantity(engine.FuelReagent);
        if (available <= FixedPoint2.Zero)
            return false;

        var consumed = FixedPoint2.Min(amount, available);
        // #Cythisiax Edited - Wizden's RemoveReagent returns the amount removed, not a success flag.
        if (_solution.RemoveReagent(fuelSoln.Value, engine.FuelReagent.Id, consumed) <= FixedPoint2.Zero)
            return false;

        return available > amount; // true if fuel remains
    }

    private void StopEngine(EntityUid uid, CombustionEngineComponent engine, EntityUid wearer, bool popup = false)
    {
        if (!engine.EngineRunning)
            return;

        SetEngineState((uid, engine), false, wearer);

        if (popup)
            _popup.PopupEntity(Loc.GetString("combustion-engine-out-of-fuel"), uid, wearer);
    }

    private void OnGetVerbs(Entity<CombustionEngineComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!HasComp<ActorComponent>(args.User) ||
            GetWearer(ent.Owner) != args.User)
            return;

        var user = args.User;
        var toggleVerb = new Verb
        {
            Text = Loc.GetString(ent.Comp.EngineRunning ? "combustion-engine-verb-off" : "combustion-engine-verb-on"),
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/zap.svg.192dpi.png")),
            Act = () => ToggleEngine(ent, user),
            Impact = LogImpact.Low,
        };

        args.Verbs.Add(toggleVerb);
    }

    private void OnGetAltVerbs(Entity<CombustionEngineComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess ||
            !HasComp<ActorComponent>(args.User) ||
            GetWearer(ent.Owner) != args.User)
            return;

        var user = args.User;
        var toggleVerb = new AlternativeVerb
        {
            Text = Loc.GetString(ent.Comp.EngineRunning ? "combustion-engine-verb-off" : "combustion-engine-verb-on"),
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/zap.svg.192dpi.png")),
            Act = () => ToggleEngine(ent, user),
        };

        args.Verbs.Add(toggleVerb);
    }

    private void ToggleEngine(Entity<CombustionEngineComponent> ent, EntityUid user)
    {
        var running = !ent.Comp.EngineRunning;
        SetEngineState(ent, running, user);
        _popup.PopupEntity(Loc.GetString(running ? "combustion-engine-started" : "combustion-engine-stopped"),
            ent.Owner, user);
    }

    private void OnDelayedExplosionTerminating(Entity<DelayedExplosionOnBreakComponent> ent, ref EntityTerminatingEvent args)
    {
        if (ent.Comp.Triggered)
            return;

        ent.Comp.Triggered = true;

        // #Cythisiax Edited - the entity is already going away, a delayed explosion would find nothing to blow up.
        _explosion.TriggerExplosive(ent.Owner); // explode on break
    }

    // #Cythisiax Edited - DamageChangedEvent is not a by-ref event in Wizden, so the handler takes it by value.
    private void OnDelayedExplosionDamageChanged(EntityUid uid, DelayedExplosionOnBreakComponent comp, DamageChangedEvent args)
    {
        if (comp.Triggered)
            return;

        if (!TryComp<PowerArmorIntegrityComponent>(uid, out var paComp))
            return;

        var integrity = FixedPoint2.Max(paComp.MaxIntegrity - _damageable.GetTotalDamage((uid, args.Damageable)), 0); // #Cythisiax Fixed - RA0002, read total damage via DamageableSystem

        if (!paComp.SteamWarned && integrity > 0 && integrity <= paComp.MaxIntegrity * 0.25f)
        {
            paComp.SteamWarned = true;
            Dirty(uid, paComp);

            var position = Transform(uid).Coordinates;
            var steam = Spawn(SmokePrototype, position);
            _smoke.StartSmoke(steam, new Solution(), 5f, 15);

            if (_containers.TryGetContainingContainer(uid, out var container) &&
                HasComp<InventoryComponent>(container.Owner))
            {
                _popup.PopupEntity(Loc.GetString("combustion-engine-steam-warning"), container.Owner, container.Owner, PopupType.LargeCaution);
            }
        }

        if (integrity <= 0)
        {
            comp.Triggered = true;

            if (_containers.TryGetContainingContainer(uid, out var container) &&
                HasComp<InventoryComponent>(container.Owner))
            {
                _popup.PopupEntity(Loc.GetString("combustion-engine-breach-warning"), container.Owner, container.Owner, PopupType.LargeCaution);
            }

            Timer.Spawn(TimeSpan.FromSeconds(comp.Delay), () =>
            {
                // #Cythisiax Added - skip it if the armor was destroyed in the meantime (the terminating handler already exploded it).
                if (!TerminatingOrDeleted(uid))
                    _explosion.TriggerExplosive(uid);
            });
        }
    }
}
