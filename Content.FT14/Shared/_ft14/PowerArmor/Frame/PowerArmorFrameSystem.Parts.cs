// #Cythisiax Added - Power armour frame part fitting, removal, breakage and examine.
using Content.Shared._ft14.OfferItem;
using Content.Shared._ft14.Vertibird;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Ghost.Components;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Repairable;
using Content.Shared.Vehicle.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Shared._ft14.PowerArmor.Frame;

public sealed partial class PowerArmorFrameSystem
{
    [Dependency] private OfferItemSystem _offer = default!;

    // The helmet being taken off right now, so its container lets it go while the pilot is inside.
    private EntityUid? _helmetComingOff;

    private void InitializeParts()
    {
        SubscribeLocalEvent<PowerArmorFrameComponent, EntInsertedIntoContainerMessage>(OnPartInserted);
        SubscribeLocalEvent<PowerArmorFrameComponent, EntRemovedFromContainerMessage>(OnPartRemoved);
        SubscribeLocalEvent<PowerArmorFrameComponent, ContainerIsInsertingAttemptEvent>(OnPartInsertAttempt);
        SubscribeLocalEvent<PowerArmorFrameComponent, ContainerIsRemovingAttemptEvent>(OnPartRemoveAttempt);
        SubscribeLocalEvent<PowerArmorFrameComponent, InteractUsingEvent>(OnFrameInteractUsing);
        SubscribeLocalEvent<PowerArmorFrameComponent, GetVerbsEvent<Verb>>(OnFrameVerbs);
        SubscribeLocalEvent<PowerArmorFrameComponent, ExaminedEvent>(OnFrameExamined);
        SubscribeLocalEvent<PowerArmorFrameComponent, PowerArmorFitPartDoAfterEvent>(OnFitDoAfter);
        SubscribeLocalEvent<PowerArmorFrameComponent, PowerArmorRemovePartDoAfterEvent>(OnRemoveDoAfter);
        SubscribeLocalEvent<PowerArmorFrameComponent, PowerArmorWeldDoAfterEvent>(OnWeldDoAfter);

        SubscribeLocalEvent<PowerArmorPartComponent, ComponentStartup>(OnPartStartup);
        SubscribeLocalEvent<PowerArmorPartComponent, DamageChangedEvent>(OnPartDamageChanged);
        SubscribeLocalEvent<PowerArmorPartComponent, ExaminedEvent>(OnPartExamined);
    }

    private static bool TryGetSlot(string containerId, out PowerArmorPartSlot slot)
    {
        foreach (var candidate in PowerArmorFrameComponent.AllSlots)
        {
            if (PowerArmorFrameComponent.ContainerId(candidate) != containerId)
                continue;

            slot = candidate;
            return true;
        }

        slot = default;
        return false;
    }

    private static string SlotKey(PowerArmorPartSlot slot)
    {
        return slot switch
        {
            PowerArmorPartSlot.Helmet => "pa-frame-slot-helmet",
            PowerArmorPartSlot.Torso => "pa-frame-slot-torso",
            PowerArmorPartSlot.LeftArm => "pa-frame-slot-arm-left",
            PowerArmorPartSlot.RightArm => "pa-frame-slot-arm-right",
            PowerArmorPartSlot.LeftLeg => "pa-frame-slot-leg-left",
            _ => "pa-frame-slot-leg-right",
        };
    }

    private bool IsBroken(Entity<PowerArmorPartComponent> part)
    {
        return GetIntegrity(part) <= FixedPoint2.Zero;
    }

    // Wizden only stores damage on entities that also have Injurable, so a part needs both to keep its own health.
    private void OnPartStartup(Entity<PowerArmorPartComponent> ent, ref ComponentStartup args)
    {
        EnsureComp<DamageableComponent>(ent.Owner);
        EnsureComp<InjurableComponent>(ent.Owner);
    }

    private void OnPartInserted(Entity<PowerArmorFrameComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!TryGetSlot(args.Container.ID, out _))
            return;

        if (!_timing.ApplyingState && TryComp<PowerArmorPartComponent>(args.Entity, out var part))
        {
            part.Frame = ent.Owner;
            part.Broken = IsBroken((args.Entity, part));
            Dirty(args.Entity, part);
        }

        NotifyPartsChanged(ent.Owner);
    }

    private void OnPartRemoved(Entity<PowerArmorFrameComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (!TryGetSlot(args.Container.ID, out _))
            return;

        if (!_timing.ApplyingState && TryComp<PowerArmorPartComponent>(args.Entity, out var part))
        {
            part.Frame = null;
            Dirty(args.Entity, part);
        }

        NotifyPartsChanged(ent.Owner);
    }

    private void OnPartInsertAttempt(Entity<PowerArmorFrameComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (!TryGetSlot(args.Container.ID, out var slot))
            return;

        if (!TryComp<PowerArmorPartComponent>(args.EntityUid, out var part) || part.Slot != slot)
            args.Cancel();
    }

    private void OnPartRemoveAttempt(Entity<PowerArmorFrameComponent> ent, ref ContainerIsRemovingAttemptEvent args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        // #Cythisiax Added - no climbing out while the frame is strapped into a vertibird seat
        if (IsPilotHeldInSeat(ent.Owner, args.Container.ID))
        {
            args.Cancel();
            _popup.PopupClient(Loc.GetString("vertibird-frame-unstrap-first"), ent.Owner, args.EntityUid);
            return;
        }

        if (!TryGetSlot(args.Container.ID, out _))
            return;

        // No pulling pieces off a suit someone is wearing, except the pilot taking off their own helmet.
        if (_vehicle.HasOperator(ent.Owner) && _helmetComingOff != args.EntityUid)
            args.Cancel();
    }

    private bool IsPilotHeldInSeat(EntityUid frame, string containerId)
    {
        return !_timing.ApplyingState &&
               TryComp<ContainerVehicleComponent>(frame, out var vehicle) &&
               vehicle.ContainerId == containerId &&
               TryComp<BuckleComponent>(frame, out var buckle) &&
               HasComp<VertibirdComponent>(buckle.BuckledTo);
    }

    /// <summary>
    /// Parts are changed on an empty frame docked at a station. The helmet also comes off and goes on anywhere, and the
    /// pilot can do that from inside. Returns the reason it can't be done, or null if it can.
    /// </summary>
    private string? GetPartChangeProblem(Entity<PowerArmorFrameComponent> frame, EntityUid user, PowerArmorPartSlot slot)
    {
        var helmet = slot == PowerArmorPartSlot.Helmet;

        if (_vehicle.GetOperatorOrNull(frame.Owner) is { } pilot && !(helmet && pilot == user))
            return "pa-frame-popup-piloted";

        if (!helmet && frame.Comp.DockedStation == null)
            return "pa-frame-popup-not-docked";

        return null;
    }

    private void OnFrameInteractUsing(Entity<PowerArmorFrameComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        // An item being offered goes to the pilot, who cannot be clicked inside the frame.
        if (_vehicle.GetOperatorOrNull(ent.Owner) is { } pilot &&
            TryComp<OfferItemComponent>(pilot, out var receiver) &&
            _offer.TryOffer((pilot, receiver), args.User, args.Used))
        {
            args.Handled = true;
            return;
        }

        if (TryComp<PowerArmorPartComponent>(args.Used, out var part))
        {
            args.Handled = true;
            StartFit(ent, args.User, (args.Used, part));
            return;
        }

        // A welder repairs the most damaged fitted part, docked or out in the field. As with the old suits,
        // the wearer cannot weld their own armor.
        if (_vehicle.GetOperatorOrNull(ent.Owner) == args.User || !TryGetMostDamagedPart(ent.Owner, out var damaged))
            return;

        if (!TryComp<RepairableComponent>(damaged.Value.Owner, out var repairable) ||
            !_tools.HasQuality(args.Used, repairable.QualityNeeded))
            return;

        // The do-after has to target the frame: a part sits in a container, where a do-after cannot reach it.
        args.Handled = _tools.UseTool(args.Used, args.User, ent.Owner, repairable.DoAfterDelay,
            repairable.QualityNeeded, new PowerArmorWeldDoAfterEvent(), repairable.FuelCost);
    }

    private void OnWeldDoAfter(Entity<PowerArmorFrameComponent> ent, ref PowerArmorWeldDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !TryGetMostDamagedPart(ent.Owner, out var damaged))
            return;

        args.Handled = true;
        _damageable.ClearAllDamage(damaged.Value.Owner);

        if (args.Used is { } tool)
        {
            _popup.PopupClient(Loc.GetString("comp-repairable-repair", ("target", damaged.Value.Owner), ("tool", tool)),
                ent.Owner, args.User);
        }
    }

    private bool TryGetMostDamagedPart(EntityUid frame, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity<PowerArmorPartComponent>? result)
    {
        result = null;
        var worst = FixedPoint2.Zero;

        foreach (var slot in PowerArmorFrameComponent.AllSlots)
        {
            if (!TryGetPart(frame, slot, out var part))
                continue;

            var damage = _damageable.GetTotalDamage(part.Value.Owner);
            if (damage <= worst)
                continue;

            worst = damage;
            result = part;
        }

        return result != null;
    }

    private void StartFit(Entity<PowerArmorFrameComponent> frame, EntityUid user, Entity<PowerArmorPartComponent> part)
    {
        if (GetPartChangeProblem(frame, user, part.Comp.Slot) is { } problem)
        {
            _popup.PopupClient(Loc.GetString(problem), frame.Owner, user);
            return;
        }

        if (TryGetPart(frame.Owner, part.Comp.Slot, out _))
        {
            _popup.PopupClient(Loc.GetString("pa-frame-popup-occupied", ("slot", Loc.GetString(SlotKey(part.Comp.Slot)))), frame.Owner, user);
            return;
        }

        var args = new DoAfterArgs(EntityManager, user, frame.Comp.FitDelay, new PowerArmorFitPartDoAfterEvent(),
            frame.Owner, target: frame.Owner, used: part.Owner)
        {
            BreakOnMove = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(args);
    }

    private void OnFitDoAfter(Entity<PowerArmorFrameComponent> ent, ref PowerArmorFitPartDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } used)
            return;

        args.Handled = true;

        if (!TryComp<PowerArmorPartComponent>(used, out var part) ||
            GetPartChangeProblem(ent, args.User, part.Slot) != null)
            return;

        if (TryGetPart(ent.Owner, part.Slot, out _) ||
            !_container.TryGetContainer(ent.Owner, PowerArmorFrameComponent.ContainerId(part.Slot), out var container))
            return;

        _container.Insert(used, container);
    }

    private void OnFrameVerbs(Entity<PowerArmorFrameComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        args.Verbs.Add(PartsWindowVerb(ent.Owner, args.User));

        var user = args.User;
        var frame = ent;

        foreach (var slot in PowerArmorFrameComponent.AllSlots)
        {
            if (GetPartChangeProblem(ent, user, slot) != null || !TryGetPart(ent.Owner, slot, out var part))
                continue;

            var captured = slot;
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("pa-frame-verb-remove-part", ("part", part.Value.Owner)),
                Category = VerbCategory.Eject,
                Priority = 1,
                Act = () => StartRemove(frame, user, captured),
            });
        }
    }

    private void StartRemove(Entity<PowerArmorFrameComponent> frame, EntityUid user, PowerArmorPartSlot slot)
    {
        if (GetPartChangeProblem(frame, user, slot) != null || !TryGetPart(frame.Owner, slot, out _))
            return;

        var args = new DoAfterArgs(EntityManager, user, frame.Comp.RemoveDelay, new PowerArmorRemovePartDoAfterEvent(slot),
            frame.Owner, target: frame.Owner)
        {
            BreakOnMove = true,
        };

        _doAfter.TryStartDoAfter(args);
    }

    private void OnRemoveDoAfter(Entity<PowerArmorFrameComponent> ent, ref PowerArmorRemovePartDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (GetPartChangeProblem(ent, args.User, args.Slot) != null ||
            !TryGetPart(ent.Owner, args.Slot, out var part) ||
            !_container.TryGetContainer(ent.Owner, PowerArmorFrameComponent.ContainerId(args.Slot), out var container))
            return;

        _helmetComingOff = args.Slot == PowerArmorPartSlot.Helmet ? part.Value.Owner : null;
        var removed = _container.Remove(part.Value.Owner, container);
        _helmetComingOff = null;

        if (!removed)
            return;

        _hands.PickupOrDrop(args.User, part.Value.Owner);
    }

    private void OnPartDamageChanged(Entity<PowerArmorPartComponent> ent, ref DamageChangedEvent args)
    {
        // The client learns about Broken through component state.
        if (_timing.ApplyingState)
            return;

        var broken = IsBroken(ent);
        if (broken == ent.Comp.Broken)
        {
            if (ent.Comp.Frame is { } sameFrame)
                UpdateAlert(sameFrame);

            return;
        }

        ent.Comp.Broken = broken;
        Dirty(ent);

        if (ent.Comp.Frame is not { } frame)
            return;

        if (_net.IsServer)
        {
            var key = broken ? "pa-frame-popup-part-broken" : "pa-frame-popup-part-repaired";
            _popup.PopupEntity(Loc.GetString(key, ("part", ent.Owner)), frame, broken ? PopupType.LargeCaution : PopupType.Medium);
        }

        NotifyPartsChanged(frame);
    }

    private void OnPartExamined(Entity<PowerArmorPartComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("pa-frame-examine-part-slot", ("slot", Loc.GetString(SlotKey(ent.Comp.Slot)))));

        if (ent.Comp.Broken)
        {
            args.PushMarkup(Loc.GetString("pa-frame-examine-part-broken"));
            return;
        }

        var integrity = GetIntegrity(ent);
        var fraction = ent.Comp.MaxIntegrity > FixedPoint2.Zero ? (float) integrity / (float) ent.Comp.MaxIntegrity : 0f;
        var color = fraction > 0.66f ? "green" : fraction > 0.33f ? "yellow" : "red";
        args.PushMarkup(Loc.GetString("pa-frame-examine-part-integrity",
            ("current", (int) integrity), ("max", (int) ent.Comp.MaxIntegrity), ("color", color)));
    }

    private void OnFrameExamined(Entity<PowerArmorFrameComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.DockedStation != null ? "pa-frame-examine-docked" : "pa-frame-examine-undocked"));

        // only admin ghosts see through the armour
        if (TryComp<GhostComponent>(args.Examiner, out var ghost) && ghost.CanGhostInteract && _vehicle.GetOperatorOrNull(ent.Owner) is { } pilot)
            args.PushMarkup(Loc.GetString("pa-frame-examine-pilot", ("pilot", Name(pilot))));

        foreach (var slot in PowerArmorFrameComponent.AllSlots)
        {
            if (!TryGetPart(ent.Owner, slot, out var part))
            {
                args.PushMarkup(Loc.GetString("pa-frame-examine-slot-empty", ("slot", Loc.GetString(SlotKey(slot)))));
                continue;
            }

            var key = part.Value.Comp.Broken ? "pa-frame-examine-slot-broken" : "pa-frame-examine-slot-fitted";
            args.PushMarkup(Loc.GetString(key, ("slot", Loc.GetString(SlotKey(slot))), ("part", part.Value.Owner)));
        }

        if (ent.Comp.Coreless)
            args.PushMarkup(Loc.GetString("pa-frame-examine-coreless"));

        if (NeedsTraining(ent))
            args.PushMarkup(Loc.GetString("pa-frame-examine-needs-training"));
    }
}
