using System.Numerics;
using Content.Shared._ft14.Mountable.Components;
using Content.Shared.Actions;
using Content.Shared.Audio;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Vehicle;
using Content.Shared.Vehicle.Components;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Vehicles;

public sealed partial class LandVehicleSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private VehicleSystem _vehicle = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LandVehicleComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<LandVehicleComponent, RefreshFrictionModifiersEvent>(OnRefreshFriction);
        SubscribeLocalEvent<LandVehicleComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<LandVehicleComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<LandVehicleComponent, ItemSlotEjectAttemptEvent>(OnEjectAttempt);
        SubscribeLocalEvent<LandVehicleComponent, StrapAttemptEvent>(OnStrapAttempt);
        SubscribeLocalEvent<LandVehicleComponent, VehicleOperatorSetEvent>(OnOperatorSet);
        SubscribeLocalEvent<LandVehicleComponent, LandVehicleHornActionEvent>(OnHorn);

        SubscribeLocalEvent<VehicleOperatorComponent, MobStateChangedEvent>(OnRiderMobState);
        SubscribeLocalEvent<ProjectilePreventCollideEvent>(OnProjectilePreventCollide);
    }

    private void OnMapInit(Entity<LandVehicleComponent> ent, ref MapInitEvent args)
    {
        RefreshEngine(ent.AsNullable());
    }

    private void OnRefreshFriction(Entity<LandVehicleComponent> ent, ref RefreshFrictionModifiersEvent args)
    {
        args.ModifyFriction(1f, ent.Comp.BrakeModifier);
    }

    private void OnInserted(Entity<LandVehicleComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (IsKeySlot(ent, args.Container.ID))
            RefreshEngine(ent.AsNullable());
    }

    private void OnRemoved(Entity<LandVehicleComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (IsKeySlot(ent, args.Container.ID))
            RefreshEngine(ent.AsNullable());
    }

    /// <summary>
    /// Nobody but the rider can pull the key from a ridden vehicle.
    /// </summary>
    private void OnEjectAttempt(Entity<LandVehicleComponent> ent, ref ItemSlotEjectAttemptEvent args)
    {
        if (args.Slot.ID is not { } slot || !IsKeySlot(ent, slot))
            return;

        if (_vehicle.GetOperatorOrNull(ent.Owner) is { } rider && args.User != rider)
            args.Cancelled = true;
    }

    /// <summary>
    /// One rider at a time, and they need the free hands to steer, so getting on never drops what they hold.
    /// </summary>
    private void OnStrapAttempt(Entity<LandVehicleComponent> ent, ref StrapAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (_vehicle.HasOperator(ent.Owner))
        {
            args.Cancelled = true;
            return;
        }

        if (!TryComp<VehicleHandBlockerComponent>(ent, out var blocker) ||
            _hands.CountFreeHands(args.Buckle.Owner) >= blocker.BlockedHands)
            return;

        args.Cancelled = true;
        if (args.Popup)
            _popup.PopupEntity(Loc.GetString("land-vehicle-need-hands", ("hands", blocker.BlockedHands)), ent, args.User);
    }

    private void OnOperatorSet(Entity<LandVehicleComponent> ent, ref VehicleOperatorSetEvent args)
    {
        // the server owns the overlay and the horn button, the client gets both from its state
        if (_net.IsClient)
            return;

        if (args.OldOperator is { } oldRider)
        {
            QueueDel(ent.Comp.Overlay);
            ent.Comp.Overlay = null;

            if (ent.Comp.HornActionEntity is { } horn)
                _actions.RemoveAction(oldRider, horn);
        }

        if (args.NewOperator is not { } rider || TerminatingOrDeleted(ent))
            return;

        if (ent.Comp.OverlayPrototype is { } overlay)
            ent.Comp.Overlay = SpawnAttachedTo(overlay, new EntityCoordinates(ent, Vector2.Zero));

        if (ent.Comp.HornSound != null)
            _actions.AddAction(rider, ref ent.Comp.HornActionEntity, ent.Comp.HornAction, ent);
    }

    private void OnHorn(Entity<LandVehicleComponent> ent, ref LandVehicleHornActionEvent args)
    {
        if (args.Handled || _vehicle.GetOperatorOrNull(ent.Owner) != args.Performer)
            return;

        _audio.PlayPredicted(ent.Comp.HornSound, ent, args.Performer);
        args.Handled = true;
    }

    private void OnRiderMobState(Entity<VehicleOperatorComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive || !HasComp<LandVehicleComponent>(ent.Comp.Vehicle))
            return;

        _buckle.Unbuckle(ent.Owner, null);
    }

    private void OnProjectilePreventCollide(ref ProjectilePreventCollideEvent args)
    {
        if (!args.Cancelled && IsOwnMount(args.Projectile.Comp.Shooter, args.OtherEntity))
            args.Cancelled = true;
    }

    /// <summary>
    /// True if the user is riding this vehicle or animal. Shots and swings start inside its body, so they have to skip it.
    /// </summary>
    public bool IsOwnMount(EntityUid? user, EntityUid target)
    {
        return TryComp<BuckleComponent>(user, out var buckle) &&
               buckle.BuckledTo == target &&
               (HasComp<LandVehicleComponent>(target) || HasComp<MountableComponent>(target));
    }

    /// <summary>
    /// Works out whether the engine runs, and updates its sound and whether the vehicle can move.
    /// </summary>
    public void RefreshEngine(Entity<LandVehicleComponent?> ent)
    {
        if (_timing.ApplyingState || TerminatingOrDeleted(ent) || !Resolve(ent, ref ent.Comp, false) ||
            !TryComp<VehicleComponent>(ent, out var vehicle))
            return;

        var ev = new VehicleCanRunEvent((ent.Owner, vehicle));
        RaiseLocalEvent(ent, ref ev);

        if (ent.Comp.EngineRunning != ev.CanRun)
        {
            ent.Comp.EngineRunning = ev.CanRun;
            Dirty(ent.Owner, ent.Comp);
        }

        _ambient.SetAmbience(ent, ev.CanRun);
        _vehicle.RefreshCanRun((ent.Owner, vehicle));
        _movement.RefreshFrictionModifiers(ent.Owner);
    }

    private bool IsKeySlot(EntityUid uid, string container)
    {
        return TryComp<GenericKeyedVehicleComponent>(uid, out var keyed) && keyed.ContainerId == container;
    }
}

public sealed partial class LandVehicleHornActionEvent : InstantActionEvent;
