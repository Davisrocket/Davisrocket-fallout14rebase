using Content.Shared._ft14.PowerArmor;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Popups;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Trigger;
using Content.Shared.Trigger.Systems;
using Content.Shared.Vehicle.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Hawkins;

/// <summary>
/// Applies the Hawkins device's focused anti-armor damage when it receives any trigger,
/// including a linked remote signal while the charge is lying loose or still airborne.
/// Also restricts the device's pressure plate to heavy targets (vehicles and power armor).
/// </summary>
public sealed partial class HawkinsShapedChargeSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private ItemToggleSystem _itemToggle = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TriggerSystem _trigger = default!;

    private static readonly ProtoId<DamageTypePrototype> StructuralDamage = "Structural";

    private readonly HashSet<Entity<PowerArmorWornComponent>> _nearbyArmor = new();
    private readonly HashSet<Entity<VehicleComponent>> _nearbyVehicles = new();
    private readonly HashSet<Entity<HawkinsShapedChargeComponent>> _nearbyCharges = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HawkinsShapedChargeComponent, TriggerEvent>(OnTriggered);

        // #Cythisiax Added - Wizden's LandMineSystem handles the same event on LandMineComponent; ours is a different
        // component, and Cancelled is order independent, so this only ever vetoes.
        SubscribeLocalEvent<HawkinsShapedChargeComponent, StepTriggerAttemptEvent>(OnStepTriggerAttempt);

        // #Cythisiax Added - a power-armor wearer suppresses ordinary collision displacement, which can prevent
        // StepTrigger from ever observing them. Check heavy-target mines when the wearer moves instead.
        SubscribeLocalEvent<PowerArmorWornComponent, MoveEvent>(OnPowerArmorMove);
    }

    private void OnStepTriggerAttempt(Entity<HawkinsShapedChargeComponent> ent, ref StepTriggerAttemptEvent args)
    {
        if (!ent.Comp.HeavyTargetsOnly)
            return;

        // #Cythisiax Edited - the fork checked MotorbikeComponent (not ported); any Wizden vehicle counts as heavy.
        if (HasComp<VehicleComponent>(args.Tripper) || HasComp<PowerArmorWornComponent>(args.Tripper))
            return;

        args.Cancelled = true;
    }

    private void OnTriggered(Entity<HawkinsShapedChargeComponent> ent, ref TriggerEvent args)
    {
        if (args.Key != null && !ent.Comp.KeysIn.Contains(args.Key))
            return;

        if (ent.Comp.Fired)
            return;

        ent.Comp.Fired = true;

        var structural = _prototypes.Index(StructuralDamage);
        var coordinates = Transform(ent).Coordinates;

        // PowerArmorWorn tracks the actual armor item, so this damages integrity instead
        // of bypassing the suit and directly injuring the wearer.
        _nearbyArmor.Clear();
        _lookup.GetEntitiesInRange(coordinates, ent.Comp.Range, _nearbyArmor);

        foreach (var wearer in _nearbyArmor)
        {
            var armor = wearer.Comp.Armor;
            if (!Exists(armor))
                continue;

            _damageable.TryChangeDamage(
                armor,
                new DamageSpecifier(structural, FixedPoint2.New(ent.Comp.ArmorDamage)),
                ignoreResistances: true,
                origin: ent.Owner);
        }

        _nearbyArmor.Clear();

        _nearbyVehicles.Clear();
        _lookup.GetEntitiesInRange(coordinates, ent.Comp.Range, _nearbyVehicles);

        foreach (var vehicle in _nearbyVehicles)
        {
            _damageable.TryChangeDamage(
                vehicle.Owner,
                new DamageSpecifier(structural, FixedPoint2.New(ent.Comp.VehicleDamage)),
                ignoreResistances: true,
                origin: ent.Owner);
        }

        _nearbyVehicles.Clear();
    }

    /// <summary>
    /// PowerArmorWorn cancels normal mob displacement collisions. That is desirable for pushing,
    /// but it also means an ordinary StepTrigger may never see a wearer walking onto a mine.
    /// This movement fallback triggers only armed, heavy-target-only mines at contact distance.
    /// </summary>
    private void OnPowerArmorMove(Entity<PowerArmorWornComponent> ent, ref MoveEvent args)
    {
        // Power armor moving into nowhere (deleted or getting stored) must not query bad coordinates, and turning in
        // place can't walk onto a mine. This runs every physics step for every wearer, so bail out early.
        if (args.OnlyRotation || !args.NewPosition.IsValid(EntityManager))
            return;

        _nearbyCharges.Clear();
        _lookup.GetEntitiesInRange(args.NewPosition, 0.55f, _nearbyCharges);

        foreach (var mine in _nearbyCharges)
        {
            if (!mine.Comp.HeavyTargetsOnly ||
                mine.Comp.Fired ||
                Deleted(mine) ||
                // Wizden mines are armed by ItemToggle (Armable keeps it one way).
                !_itemToggle.IsActivated(mine.Owner) ||
                // Held, worn, and stored mines are inside containers. Only loose/anchored mines
                // physically placed in the world may act as pressure devices.
                _container.IsEntityInContainer(mine))
            {
                continue;
            }

            _popup.PopupCoordinates(
                Loc.GetString("land-mine-triggered", ("mine", mine.Owner)),
                Transform(mine).Coordinates,
                ent.Owner,
                PopupType.LargeCaution);
            _trigger.Trigger(mine.Owner, ent.Owner, TriggerSystem.DefaultTriggerKey);
            break;
        }

        _nearbyCharges.Clear();
    }
}
