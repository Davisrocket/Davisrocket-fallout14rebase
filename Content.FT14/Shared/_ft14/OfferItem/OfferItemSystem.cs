// #Cythisiax Added - offering held items to another player, ported from the fork (Content.*/OfferItem).
// Press the key with something in hand, click someone, they accept from the alert.
using Content.Shared.ActionBlocker;
using Content.Shared.Alert;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Rotatable;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Shared._ft14.OfferItem;

public sealed partial class OfferItemSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OfferItemComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<OfferItemComponent, AcceptOfferAlertEvent>(OnAccept);
        SubscribeLocalEvent<OfferItemComponent, PlayerDetachedEvent>(OnDetached);
        SubscribeLocalEvent<OfferItemComponent, ComponentShutdown>(OnShutdown);

        CommandBinds.Builder
            .Bind(OfferItemKeyFunctions.OfferItem, new PointerInputCmdHandler(OnOfferKey))
            .Register<OfferItemSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<OfferItemSystem>();
    }

    // Returns false so anything else on the same key (flipping objects) still runs.
    private bool OnOfferKey(ICommonSession? session, EntityCoordinates coordinates, EntityUid clicked)
    {
        if (session?.AttachedEntity is not { Valid: true } user ||
            !TryComp<OfferItemComponent>(user, out var comp))
        {
            return false;
        }

        // Pressing again takes the offer back.
        if (comp.Item != null)
        {
            Cancel((user, comp));
            return false;
        }

        // The key is shared with flipping: pointing at something flippable only flips it.
        if (HasComp<FlippableComponent>(clicked) || !_actionBlocker.CanInteract(user, null))
            return false;

        if (!_hands.TryGetActiveItem(user, out var item) || HasComp<VirtualItemComponent>(item))
        {
            _popup.PopupEntity(Loc.GetString("offer-item-empty-hand"), user, user);
            return false;
        }

        if (!_hands.CanDrop(user, item.Value))
        {
            _popup.PopupEntity(Loc.GetString("offer-item-cant-give"), user, user);
            return false;
        }

        comp.Item = item;
        Dirty(user, comp);
        return false;
    }

    private void OnInteractUsing(Entity<OfferItemComponent> ent, ref InteractUsingEvent args)
    {
        if (!args.Handled)
            args.Handled = TryOffer(ent, args.User, args.Used);
    }

    /// <summary>
    /// Offers the item <paramref name="user"/> has picked to give away to this mob. Also used by power armour frames for their pilot.
    /// </summary>
    public bool TryOffer(Entity<OfferItemComponent> ent, EntityUid user, EntityUid used)
    {
        if (user == ent.Owner ||
            ent.Comp.OfferedBy != null ||
            !TryComp<OfferItemComponent>(user, out var giver) ||
            giver.Item != used ||
            giver.Target != null ||
            _mobState.IsIncapacitated(ent) ||
            !InRange((user, giver), ent))
        {
            return false;
        }

        giver.Target = ent;
        ent.Comp.OfferedBy = user;
        Dirty(user, giver);
        Dirty(ent);
        _alerts.ShowAlert(ent.Owner, ent.Comp.OfferAlert);

        _popup.PopupEntity(Loc.GetString("offer-item-try-give",
                ("item", Identity.Entity(used, EntityManager)),
                ("target", Identity.Entity(ent, EntityManager))),
            user,
            user);
        _popup.PopupEntity(Loc.GetString("offer-item-try-give-target",
                ("user", Identity.Entity(user, EntityManager)),
                ("item", Identity.Entity(used, EntityManager))),
            user,
            ent);

        return true;
    }

    private void OnAccept(Entity<OfferItemComponent> ent, ref AcceptOfferAlertEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (ent.Comp.OfferedBy is not { } user ||
            !TryComp<OfferItemComponent>(user, out var giver) ||
            giver.Target != ent.Owner ||
            giver.Item is not { } item)
        {
            ent.Comp.OfferedBy = null;
            Dirty(ent);
            _alerts.ClearAlert(ent.Owner, ent.Comp.OfferAlert);
            return;
        }

        if (!StillValid((user, giver)) || !_hands.CanDrop(user, item))
        {
            Cancel((user, giver));
            return;
        }

        // Keeps the offer open so they can free the hand and click again.
        if (!_hands.TryPickup(ent, item))
        {
            _popup.PopupEntity(Loc.GetString("offer-item-full-hand"), ent, ent);
            return;
        }

        _popup.PopupEntity(Loc.GetString("offer-item-give",
                ("item", Identity.Entity(item, EntityManager)),
                ("target", Identity.Entity(ent, EntityManager))),
            user,
            user);
        _popup.PopupEntity(Loc.GetString("offer-item-give-target",
                ("user", Identity.Entity(user, EntityManager)),
                ("item", Identity.Entity(item, EntityManager))),
            user,
            ent);

        Cancel((user, giver), false);

        var ev = new OfferItemGivenEvent(item, ent);
        RaiseLocalEvent(user, ref ev);
    }

    private void OnDetached(Entity<OfferItemComponent> ent, ref PlayerDetachedEvent args)
    {
        CancelBoth(ent, true);
    }

    private void OnShutdown(Entity<OfferItemComponent> ent, ref ComponentShutdown args)
    {
        CancelBoth(ent, false);
    }

    private void CancelBoth(Entity<OfferItemComponent> ent, bool popup)
    {
        if (ent.Comp.Item != null)
            Cancel(ent, popup);

        if (TryComp<OfferItemComponent>(ent.Comp.OfferedBy, out var giver))
            Cancel((ent.Comp.OfferedBy.Value, giver), popup);
    }

    /// <summary>
    /// Ends this mob's own offer.
    /// </summary>
    private void Cancel(Entity<OfferItemComponent> ent, bool popup = true)
    {
        var item = ent.Comp.Item;
        var target = ent.Comp.Target;
        ent.Comp.Item = null;
        ent.Comp.Target = null;

        if (!TerminatingOrDeleted(ent.Owner))
            Dirty(ent);

        if (!TryComp<OfferItemComponent>(target, out var receiver) || receiver.OfferedBy != ent.Owner)
            return;

        receiver.OfferedBy = null;

        if (TerminatingOrDeleted(target.Value))
            return;

        Dirty(target.Value, receiver);
        _alerts.ClearAlert(target.Value, receiver.OfferAlert);

        if (!popup || item == null || TerminatingOrDeleted(item.Value) || TerminatingOrDeleted(ent.Owner))
            return;

        _popup.PopupEntity(Loc.GetString("offer-item-no-give",
                ("item", Identity.Entity(item.Value, EntityManager)),
                ("target", Identity.Entity(target.Value, EntityManager))),
            ent,
            ent);
        _popup.PopupEntity(Loc.GetString("offer-item-no-give-target",
                ("user", Identity.Entity(ent, EntityManager)),
                ("item", Identity.Entity(item.Value, EntityManager))),
            ent,
            target.Value);
    }

    private bool InRange(Entity<OfferItemComponent> giver, EntityUid target)
    {
        return _transform.InRange(Transform(giver).Coordinates,
            Transform(target).Coordinates,
            giver.Comp.MaxOfferDistance);
    }

    private bool StillValid(Entity<OfferItemComponent> giver)
    {
        if (giver.Comp.Item is not { } item ||
            TerminatingOrDeleted(item) ||
            !_hands.IsHolding(giver.Owner, item) ||
            _mobState.IsIncapacitated(giver))
        {
            return false;
        }

        return giver.Comp.Target is not { } target ||
               !TerminatingOrDeleted(target) && !_mobState.IsIncapacitated(target) && InRange(giver, target);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<OfferItemComponent, HandsComponent>();
        while (query.MoveNext(out var uid, out var comp, out _))
        {
            if (comp.Item != null && !StillValid((uid, comp)))
                Cancel((uid, comp));
        }
    }
}
