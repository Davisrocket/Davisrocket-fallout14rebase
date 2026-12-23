// #Cythisiax Added - ported from fork Content.Server/Carrying/CarryingSystem.cs
// Not ported yet: pseudo-item stuffing into storage, the power armor carry restriction, the choke-carry
// (BeingDoubleGrabbed) throw wording, and the misfits chat emotes (their locale keys are not in Wizden).
// Escape is a struggle do-after against the carrier, since Wizden's EscapeInventory only handles containers.
// Mass contests are inlined as a plain mass ratio because Wizden has no ContestsSystem.
using System.Numerics;
using Content.Shared._ft14.Carrying;
using Content.Shared._ft14.SuperMutant;
using Content.Shared._ft14.SpecialStats;
using Content.Shared.ActionBlocker;
using Content.Shared.Buckle.Components;
using Content.Shared.Climbing.Events;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item;
using Content.Shared.DoAfter;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics.Components;

namespace Content.Server._ft14.Carrying;

public sealed partial class CarryingSystem : EntitySystem
{
    /// <summary>
    /// Average human mass the carrier's strength is compared against.
    /// </summary>
    private const float AverageMass = 80f;

    /// <summary>
    /// Base struggle time (seconds) for escaping a carry, scaled by the carrier/victim mass ratio.
    /// </summary>
    private const float BaseEscapeTime = 5f;

    [Dependency] private SharedVirtualItemSystem _virtualItem = default!;
    [Dependency] private CarryingSlowdownSystem _slowdown = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private StandingStateSystem _standingState = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CarriableComponent, GetVerbsEvent<AlternativeVerb>>(AddCarryVerb);
        SubscribeLocalEvent<CarryingComponent, VirtualItemDeletedEvent>(OnVirtualItemDeleted);
        SubscribeLocalEvent<CarryingComponent, BeforeThrowEvent>(OnThrow);
        SubscribeLocalEvent<CarryingComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<CarryingComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<BeingCarriedComponent, InteractionAttemptEvent>(OnInteractionAttempt);
        SubscribeLocalEvent<BeingCarriedComponent, MoveInputEvent>(OnMoveInput);
        SubscribeLocalEvent<BeingCarriedComponent, UpdateCanMoveEvent>(OnMoveAttempt);
        SubscribeLocalEvent<BeingCarriedComponent, StandAttemptEvent>(OnStandAttempt);
        SubscribeLocalEvent<BeingCarriedComponent, GettingInteractedWithAttemptEvent>(OnInteractedWith);
        SubscribeLocalEvent<BeingCarriedComponent, PullAttemptEvent>(OnPullAttempt);
        SubscribeLocalEvent<BeingCarriedComponent, StartClimbEvent>(OnStartClimb);
        SubscribeLocalEvent<BeingCarriedComponent, BuckledEvent>(OnBuckled);
        SubscribeLocalEvent<CarriableComponent, CarryDoAfterEvent>(OnPickupDoAfter);
        SubscribeLocalEvent<BeingCarriedComponent, CarryEscapeDoAfterEvent>(OnEscapeDoAfter);
    }

    private void AddCarryVerb(EntityUid uid, CarriableComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || !_mobState.IsAlive(args.User)
            || !CanCarry(args.User, uid, component)
            || HasComp<CarryingComponent>(args.User)
            || HasComp<BeingCarriedComponent>(args.User) || HasComp<BeingCarriedComponent>(args.Target)
            || args.User == args.Target)
            return;

        AlternativeVerb verb = new()
        {
            Act = () =>
            {
                StartCarryDoAfter(args.User, uid, component);
            },
            Text = Loc.GetString("carry-verb"),
            Priority = 2
        };
        args.Verbs.Add(verb);
    }

    /// <summary>
    /// The carried entity is stored as 2 virtual items, so when one is deleted the carry is dropped.
    /// </summary>
    private void OnVirtualItemDeleted(EntityUid uid, CarryingComponent component, VirtualItemDeletedEvent args)
    {
        if (!HasComp<CarriableComponent>(args.BlockingEntity))
            return;

        DropCarried(uid, args.BlockingEntity);
    }

    /// <summary>
    /// Throws the carried person by passing the throw through the virtual item to the carried entity.
    /// </summary>
    private void OnThrow(EntityUid uid, CarryingComponent component, ref BeforeThrowEvent args)
    {
        if (!TryComp<VirtualItemComponent>(args.ItemUid, out var virtItem)
            || !HasComp<CarriableComponent>(virtItem.BlockingEntity))
            return;

        args.ItemUid = virtItem.BlockingEntity;
        args.ThrowSpeed *= MassRatio(uid, virtItem.BlockingEntity);
    }

    private void OnParentChanged(EntityUid uid, CarryingComponent component, ref EntParentChangedMessage args)
    {
        var xform = Transform(uid);
        if (xform.MapUid != args.OldMapId || xform.ParentUid == xform.GridUid)
            return;

        DropCarried(uid, component.Carried);
    }

    private void OnMobStateChanged(EntityUid uid, CarryingComponent component, MobStateChangedEvent args)
    {
        DropCarried(uid, component.Carried);
    }

    /// <summary>
    /// Only let the person being carried interact with their carrier and things on their person.
    /// </summary>
    private void OnInteractionAttempt(EntityUid uid, BeingCarriedComponent component, ref InteractionAttemptEvent args)
    {
        if (args.Target == null)
            return;

        var targetParent = Transform(args.Target.Value).ParentUid;

        if (args.Target.Value != component.Carrier && targetParent != component.Carrier && targetParent != uid)
            args.Cancelled = true;
    }

    /// <summary>
    /// Directional input starts a struggle do-after; the heavier the carrier, the longer it takes.
    /// </summary>
    private void OnMoveInput(EntityUid uid, BeingCarriedComponent component, ref MoveInputEvent args)
    {
        if (!args.HasDirectionalMovement || component.EscapeDoAfter != null)
            return;

        if (!_actionBlocker.CanInteract(uid, component.Carrier))
            return;

        var ev = new CarryEscapeDoAfterEvent();
        var doAfterArgs = new DoAfterArgs(EntityManager, uid, TimeSpan.FromSeconds(BaseEscapeTime * MassRatio(component.Carrier, uid)), ev, uid, target: component.Carrier)
        {
            BreakOnDamage = true,
            NeedHand = false
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs, out var id))
            component.EscapeDoAfter = id;
    }

    private void OnEscapeDoAfter(EntityUid uid, BeingCarriedComponent component, CarryEscapeDoAfterEvent args)
    {
        component.EscapeDoAfter = null;

        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        DropCarried(component.Carrier, uid);
    }

    private void OnMoveAttempt(EntityUid uid, BeingCarriedComponent component, UpdateCanMoveEvent args)
    {
        args.Cancel();
    }

    private void OnStandAttempt(EntityUid uid, BeingCarriedComponent component, StandAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnInteractedWith(EntityUid uid, BeingCarriedComponent component, ref GettingInteractedWithAttemptEvent args)
    {
        if (args.Uid != component.Carrier)
            args.Cancelled = true;
    }

    private void OnPullAttempt(EntityUid uid, BeingCarriedComponent component, PullAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnStartClimb(EntityUid uid, BeingCarriedComponent component, ref StartClimbEvent args)
    {
        DropCarried(component.Carrier, uid);
    }

    private void OnBuckled(EntityUid uid, BeingCarriedComponent component, ref BuckledEvent args)
    {
        DropCarried(component.Carrier, uid);
    }

    private void OnPickupDoAfter(EntityUid uid, CarriableComponent component, CarryDoAfterEvent args)
    {
        component.PickupInProgress = false;

        if (args.Handled || args.Cancelled
            || !CanCarry(args.Args.User, uid, component))
            return;

        Carry(args.Args.User, uid);
        args.Handled = true;
    }

    private void StartCarryDoAfter(EntityUid carrier, EntityUid carried, CarriableComponent component)
    {
        if (!TryComp<PhysicsComponent>(carrier, out var carrierPhysics)
            || !TryComp<PhysicsComponent>(carried, out var carriedPhysics)
            || carriedPhysics.Mass > carrierPhysics.Mass * 2f)
        {
            _popup.PopupEntity(Loc.GetString("carry-too-heavy"), carried, carrier, PopupType.SmallCaution);
            return;
        }

        var length = TimeSpan.FromSeconds(component.PickupDuration
                    * MassRatio(carried, carrier)
                    * (_standingState.IsDown(carried) ? 0.5f : 1));

        component.PickupInProgress = true;

        var ev = new CarryDoAfterEvent();
        var args = new DoAfterArgs(EntityManager, carrier, length, ev, carried, target: carried)
        {
            BreakOnMove = true,
            NeedHand = true
        };

        if (!_doAfter.TryStartDoAfter(args))
        {
            component.PickupInProgress = false;
            return;
        }

        // Show a popup to the person getting picked up
        _popup.PopupEntity(Loc.GetString("carry-started", ("carrier", carrier)), carried, carried, PopupType.Small);
    }

    private void Carry(EntityUid carrier, EntityUid carried)
    {
        if (TryComp<PullableComponent>(carried, out var pullable))
            _pulling.TryStopPull(carried, pullable);

        _transform.AttachToGridOrMap(carrier);
        _transform.AttachToGridOrMap(carried);
        _transform.SetCoordinates(carried, Transform(carrier).Coordinates);
        _transform.SetParent(carried, carrier);
        _virtualItem.TrySpawnVirtualItemInHand(carried, carrier);
        _virtualItem.TrySpawnVirtualItemInHand(carried, carrier);
        var carryingComp = EnsureComp<CarryingComponent>(carrier);
        ApplyCarrySlowdown(carrier, carried);
        var carriedComp = EnsureComp<BeingCarriedComponent>(carried);
        EnsureComp<KnockedDownComponent>(carried);

        carryingComp.Carried = carried;
        carriedComp.Carrier = carrier;

        _actionBlocker.UpdateCanMove(carried);
    }

    /// <summary>
    /// Attempts to carry <paramref name="toCarry"/> immediately, skipping the pickup do-after.
    /// </summary>
    public bool TryCarry(EntityUid carrier, EntityUid toCarry, CarriableComponent? carriedComp = null)
    {
        if (!Resolve(toCarry, ref carriedComp, false)
            || !CanCarry(carrier, toCarry, carriedComp)
            || HasComp<BeingCarriedComponent>(carrier)
            || HasComp<ItemComponent>(carrier)
            || MassRatio(carrier, toCarry) < 0.5f)
            return false;

        Carry(carrier, toCarry);

        return true;
    }

    public void DropCarried(EntityUid carrier, EntityUid carried)
    {
        RemComp<CarryingComponent>(carrier); // get rid of this first so we don't recursively fire that event
        RemComp<CarryingSlowdownComponent>(carrier);

        if (TryComp<BeingCarriedComponent>(carried, out var being))
        {
            if (being.EscapeDoAfter != null)
                _doAfter.Cancel(being.EscapeDoAfter);

            RemComp<BeingCarriedComponent>(carried);
        }

        RemComp<KnockedDownComponent>(carried);
        _actionBlocker.UpdateCanMove(carried);
        _virtualItem.DeleteInHandsMatching(carrier, carried);
        _transform.AttachToGridOrMap(carried);
        _standingState.Stand(carried);
        _movementSpeed.RefreshMovementSpeedModifiers(carrier);
    }

    private void ApplyCarrySlowdown(EntityUid carrier, EntityUid carried)
    {
        if (HasComp<CanFiremanCarryComponent>(carrier))
        {
            var firemanSlowdown = EnsureComp<CarryingSlowdownComponent>(carrier);
            _slowdown.SetModifier(carrier, 1f, 1f, firemanSlowdown);
            return;
        }

        var massRatio = TryComp<PhysicsComponent>(carrier, out var carrierPhysics)
            ? carrierPhysics.Mass / AverageMass
            : 1f;
        var massRatioSq = MathF.Pow(massRatio, 2);
        var modifier = 1 - 0.15f / massRatioSq;
        modifier = Math.Max(0.1f, modifier);

        var slowdownComp = EnsureComp<CarryingSlowdownComponent>(carrier);
        _slowdown.SetModifier(carrier, modifier, modifier, slowdownComp);
    }

    public bool CanCarry(EntityUid carrier, EntityUid carried, CarriableComponent? carriedComp = null)
    {
        if (!Resolve(carried, ref carriedComp, false)
            || carriedComp.PickupInProgress
            || !HasComp<Robust.Shared.Map.Components.MapGridComponent>(Transform(carrier).ParentUid)
            || HasComp<BeingCarriedComponent>(carrier)
            || HasComp<BeingCarriedComponent>(carried)
            // Super mutants and nightkin are too big to be picked up, as in the fork.
            || HasComp<MutantPhysiologyComponent>(carried)
            || !TryComp<HandsComponent>(carrier, out var hands)
            || _hands.CountFreeHands((carrier, hands)) < carriedComp.FreeHandsRequired)
            return false;

        return true;
    }

    /// <summary>
    /// Ratio of <paramref name="performer"/> mass to <paramref name="other"/> mass, clamped so one
    /// lopsided pair cannot make a carry instant or impossible. Returns 1 when either has no physics.
    /// </summary>
    private float MassRatio(EntityUid performer, EntityUid other)
    {
        if (!TryComp<PhysicsComponent>(performer, out var performerPhysics)
            || !TryComp<PhysicsComponent>(other, out var otherPhysics)
            || otherPhysics.Mass <= 0)
            return 1f;

        return Math.Clamp(performerPhysics.Mass / otherPhysics.Mass, 0.25f, 4f);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<BeingCarriedComponent>();
        while (query.MoveNext(out var carried, out var comp))
        {
            var carrier = comp.Carrier;
            if (carrier is not { Valid: true } || carried is not { Valid: true })
                continue;

            // Sometimes an entity is re-parented without a proper reparent event (disposals, cryo);
            // drop it, otherwise it behaves weirdly.
            if (Transform(carried).ParentUid != carrier)
            {
                DropCarried(carrier, carried);
                continue;
            }

            // Keep the carried entity centred on the carrier, as gravity pulls can offset it.
            var xform = Transform(carried);
            if (!xform.LocalPosition.Equals(Vector2.Zero))
            {
                xform.LocalPosition = Vector2.Zero;
            }
        }
    }
}
