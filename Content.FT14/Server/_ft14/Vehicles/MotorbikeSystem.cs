using Content.Server.Administration;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._ft14.Vehicles;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Repairable;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Content.Shared.Vehicle.Components;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Vehicles;

/// <summary>
/// Motorbike fuel, refuelling, renaming, and burning down once wrecked.
/// </summary>
public sealed partial class MotorbikeSystem : SharedMotorbikeSystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private QuickDialogSystem _quickDialog = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private VehicleSystem _vehicle = default!;

    private static readonly ProtoId<ToolQualityPrototype> WeldingQuality = "Welding";

    private const int MaxNameLength = 64;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MotorbikeComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MotorbikeComponent, EntInsertedIntoContainerMessage>(OnKeyInserted);
        SubscribeLocalEvent<MotorbikeComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(RepairableSystem)]);
        SubscribeLocalEvent<MotorbikeComponent, MotorbikeRefuelDoAfterEvent>(OnRefuelDoAfter);
        SubscribeLocalEvent<MotorbikeComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<MotorbikeComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MotorbikeComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MotorbikeComponent, LandVehicleComponent, VehicleComponent>();
        while (query.MoveNext(out var uid, out var bike, out var land, out var vehicle))
        {
            if (bike.Burning)
            {
                if (bike.ExplodeAt <= _timing.CurTime)
                    Explode((uid, bike), vehicle);

                continue;
            }

            if (!land.EngineRunning || vehicle.Operator is not { } rider)
                continue;

            bike.FuelAccumulator += bike.FuelUsePerSecond * frameTime;
            if (bike.FuelAccumulator < 1f)
                continue;

            var amount = MathF.Floor(bike.FuelAccumulator);
            bike.FuelAccumulator -= amount;

            if (_solution.TryGetSolution(uid, bike.FuelSolution, out var tank))
                _solution.RemoveReagent(tank.Value, bike.FuelReagent.Id, FixedPoint2.New(amount));

            RefreshFuel((uid, bike));
            if (!bike.HasFuel)
                _popup.PopupEntity(Loc.GetString("motorbike-out-of-fuel"), uid, rider);
        }
    }

    private void OnMapInit(Entity<MotorbikeComponent> ent, ref MapInitEvent args)
    {
        RefreshFuel(ent);
    }

    private void OnKeyInserted(Entity<MotorbikeComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        // also reached while a saved bike loads with its key in
        if (MetaData(ent).EntityLifeStage < EntityLifeStage.MapInitialized || !IsKeyIn(ent) || ent.Comp.Burning)
            return;

        RefreshFuel(ent);
        if (!ent.Comp.HasFuel)
            _popup.PopupEntity(Loc.GetString("motorbike-out-of-fuel"), ent);
    }

    private void OnInteractUsing(Entity<MotorbikeComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Burning)
            return;

        if (_tool.HasQuality(args.Used, WeldingQuality))
        {
            if (_vehicle.GetOperatorOrNull(ent.Owner) == args.User)
            {
                _popup.PopupEntity(Loc.GetString("motorbike-repair-riding"), ent, args.User);
                args.Handled = true;
            }
            else if (_damageable.GetTotalDamage(ent.Owner) == FixedPoint2.Zero)
            {
                _popup.PopupEntity(Loc.GetString("motorbike-repair-full"), ent, args.User);
                args.Handled = true;
            }

            return; // anything else is a normal repair
        }

        if (!_solution.TryGetDrainableSolution(args.Used, out _, out _))
            return;

        args.Handled = true;
        if (GetRefuelProblem(ent, args.Used, out _) is { } problem)
        {
            _popup.PopupEntity(Loc.GetString(problem), ent, args.User);
            return;
        }

        if (_doAfter.IsRunning(ent.Comp.RefuelDoAfter))
        {
            _popup.PopupEntity(Loc.GetString("motorbike-refuel-busy"), ent, args.User);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager,
            args.User,
            ent.Comp.RefillDelay,
            new MotorbikeRefuelDoAfterEvent(),
            ent,
            target: ent,
            used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter, out ent.Comp.RefuelDoAfter))
            _popup.PopupEntity(Loc.GetString("motorbike-refuel-start"), ent, args.User);
    }

    private void OnRefuelDoAfter(Entity<MotorbikeComponent> ent, ref MotorbikeRefuelDoAfterEvent args)
    {
        ent.Comp.RefuelDoAfter = null;

        if (args.Handled || args.Cancelled || ent.Comp.Burning || args.Used is not { } source)
            return;

        args.Handled = true;
        if (GetRefuelProblem(ent, source, out var amount) is { } problem)
        {
            _popup.PopupEntity(Loc.GetString(problem), ent, args.User);
            return;
        }

        if (!_solution.TryGetDrainableSolution(source, out var from, out _) ||
            !_solution.TryGetSolution(ent.Owner, ent.Comp.FuelSolution, out var tank))
            return;

        var taken = _solution.RemoveReagent(from.Value, ent.Comp.FuelReagent.Id, amount);
        _solution.TryAddReagent(tank.Value, ent.Comp.FuelReagent.Id, taken, out _);
        RefreshFuel(ent);

        _audio.PlayPvs(ent.Comp.RefillSound, ent);
        _popup.PopupEntity(Loc.GetString("motorbike-refuel-done", ("amount", taken)), ent, args.User);
    }

    /// <summary>
    /// Returns the message for why this container can't refuel the bike, or null and how much it would add.
    /// </summary>
    private LocId? GetRefuelProblem(Entity<MotorbikeComponent> ent, EntityUid source, out FixedPoint2 amount)
    {
        amount = FixedPoint2.Zero;

        if (!_solution.TryGetDrainableSolution(source, out _, out var from) ||
            !_solution.TryGetSolution(ent.Owner, ent.Comp.FuelSolution, out _, out var tank))
            return "motorbike-refuel-no-fuel";

        var available = from.GetTotalPrototypeQuantity(ent.Comp.FuelReagent);
        if (available <= FixedPoint2.Zero)
            return "motorbike-refuel-no-fuel";

        if (from.Volume != available)
            return "motorbike-refuel-contaminated";

        if (tank.AvailableVolume <= FixedPoint2.Zero)
            return "motorbike-refuel-full";

        if (IsKeyIn(ent))
            return "motorbike-refuel-running";

        amount = FixedPoint2.Min(ent.Comp.RefillAmount, FixedPoint2.Min(available, tank.AvailableVolume));
        return null;
    }

    private void OnDamageChanged(Entity<MotorbikeComponent> ent, ref DamageChangedEvent args)
    {
        if (ent.Comp.Burning || _damageable.GetTotalDamage(ent.Owner) < ent.Comp.MaxIntegrity)
            return;

        ent.Comp.Burning = true;
        ent.Comp.ExplodeAt = _timing.CurTime + ent.Comp.ExplosionDelay;
        Dirty(ent);

        _audio.PlayPvs(ent.Comp.FuseSound, ent);
        LandVehicle.RefreshEngine(ent.Owner);
    }

    private void Explode(Entity<MotorbikeComponent> ent, VehicleComponent vehicle)
    {
        if (vehicle.Operator is { } rider)
            _buckle.Unbuckle(rider, null);

        _explosion.QueueExplosion(ent,
            ent.Comp.ExplosionType,
            ent.Comp.ExplosionTotalIntensity,
            ent.Comp.ExplosionSlope,
            ent.Comp.ExplosionMaxTileIntensity);

        QueueDel(ent);
    }

    private void OnExamined(Entity<MotorbikeComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !_solution.TryGetSolution(ent.Owner, ent.Comp.FuelSolution, out _, out var tank))
            return;

        args.PushMarkup(Loc.GetString("motorbike-examine-fuel",
            ("current", tank.GetTotalPrototypeQuantity(ent.Comp.FuelReagent)),
            ("max", tank.MaxVolume)));
    }

    private void OnGetVerbs(Entity<MotorbikeComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !TryComp<ActorComponent>(args.User, out var actor))
            return;

        var bike = ent.Owner;
        var session = actor.PlayerSession;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("motorbike-verb-rename"),
            Impact = LogImpact.Low,
            Act = () => _quickDialog.OpenDialog(session,
                Loc.GetString("motorbike-verb-rename"),
                Loc.GetString("motorbike-rename-prompt"),
                (string name) =>
                {
                    name = name.Trim();
                    if (name.Length is > 0 and <= MaxNameLength && !TerminatingOrDeleted(bike))
                        _meta.SetEntityName(bike, name);
                }),
        });
    }

    private void RefreshFuel(Entity<MotorbikeComponent> ent)
    {
        var hasFuel = _solution.TryGetSolution(ent.Owner, ent.Comp.FuelSolution, out _, out var tank) &&
                      tank.GetTotalPrototypeQuantity(ent.Comp.FuelReagent) > FixedPoint2.Zero;

        if (ent.Comp.HasFuel == hasFuel)
            return;

        ent.Comp.HasFuel = hasFuel;
        Dirty(ent);
        LandVehicle.RefreshEngine(ent.Owner);
    }

    private bool IsKeyIn(EntityUid bike)
    {
        return TryComp<GenericKeyedVehicleComponent>(bike, out var keyed) &&
               _itemSlots.GetItemOrNull(bike, keyed.ContainerId) != null;
    }
}
