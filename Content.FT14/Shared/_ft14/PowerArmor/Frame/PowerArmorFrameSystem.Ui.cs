// #Cythisiax Added - The parts window of a power armour frame. It only starts the same steps as the verbs do,
// so docking, delays and the checks stay in Docking and Parts.
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Verbs;

namespace Content.Shared._ft14.PowerArmor.Frame;

public sealed partial class PowerArmorFrameSystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedBatterySystem _battery = default!;

    private static readonly TimeSpan UiInterval = TimeSpan.FromSeconds(0.5);
    private TimeSpan _nextUi;

    private void InitializeUi()
    {
        SubscribeLocalEvent<PowerArmorFrameComponent, ActivateInWorldEvent>(OnFrameActivate);

        Subs.BuiEvents<PowerArmorFrameComponent>(PowerArmorFrameUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<PowerArmorSlotMessage>(OnUiSlot);
            subs.Event<PowerArmorCoreMessage>(OnUiCore);
            subs.Event<PowerArmorDockMessage>(OnUiDock);
        });
    }

    // Open windows are refreshed on a timer, which also covers damage, repairs and core drain.
    private void UpdateUi()
    {
        if (_net.IsClient || _timing.CurTime < _nextUi)
            return;

        _nextUi = _timing.CurTime + UiInterval;

        var query = EntityQueryEnumerator<PowerArmorFrameComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_ui.IsUiOpen(uid, PowerArmorFrameUiKey.Key))
                SendUiState((uid, comp));
        }
    }

    private void OnFrameActivate(Entity<PowerArmorFrameComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || _vehicle.HasOperator(ent.Owner))
            return;

        args.Handled = true;
        OpenPartsWindow(ent.Owner, args.User);
    }

    private void OpenPartsWindow(EntityUid frame, EntityUid user)
    {
        _ui.TryOpenUi(frame, PowerArmorFrameUiKey.Key, user, predicted: true);
    }

    private Verb PartsWindowVerb(EntityUid frame, EntityUid user)
    {
        return new Verb
        {
            Text = Loc.GetString("pa-frame-verb-open-window"),
            Priority = 3,
            Act = () => OpenPartsWindow(frame, user),
        };
    }

    private void OnUiOpened(Entity<PowerArmorFrameComponent> ent, ref BoundUIOpenedEvent args)
    {
        SendUiState(ent);
    }

    private void SendUiState(Entity<PowerArmorFrameComponent> ent)
    {
        if (_net.IsClient)
            return;

        var slots = new List<PowerArmorSlotState>();
        foreach (var slot in PowerArmorFrameComponent.AllSlots)
        {
            if (!TryGetPart(ent.Owner, slot, out var part))
            {
                slots.Add(new PowerArmorSlotState(slot, null, string.Empty, 0, 0, false));
                continue;
            }

            slots.Add(new PowerArmorSlotState(slot, GetNetEntity(part.Value.Owner), Name(part.Value.Owner),
                (int) GetIntegrity(part.Value), (int) part.Value.Comp.MaxIntegrity, part.Value.Comp.Broken));
        }

        NetEntity? core = null;
        var charge = 0f;
        if (_powerCell.TryGetBatteryFromSlot(ent.Owner, out var battery))
        {
            core = GetNetEntity(battery.Value.Owner);
            charge = _battery.GetChargeLevel(battery.Value.AsNullable());
        }

        _ui.SetUiState(ent.Owner, PowerArmorFrameUiKey.Key,
            new PowerArmorFrameUiState(slots, ent.Comp.DockedStation != null, _vehicle.HasOperator(ent.Owner), core, charge, ent.Comp.Coreless));
    }

    private void OnUiSlot(Entity<PowerArmorFrameComponent> ent, ref PowerArmorSlotMessage args)
    {
        // The slot comes from the client.
        if (Array.IndexOf(PowerArmorFrameComponent.AllSlots, args.Slot) < 0)
            return;

        if (TryGetPart(ent.Owner, args.Slot, out _))
        {
            if (_vehicle.HasOperator(ent.Owner))
                _popup.PopupClient(Loc.GetString("pa-frame-popup-piloted"), ent.Owner, args.Actor);
            else if (ent.Comp.DockedStation == null)
                _popup.PopupClient(Loc.GetString("pa-frame-popup-not-docked"), ent.Owner, args.Actor);
            else
                StartRemove(ent, args.Actor, args.Slot);

            return;
        }

        foreach (var held in _hands.EnumerateHeld(args.Actor))
        {
            if (!TryComp<PowerArmorPartComponent>(held, out var part) || part.Slot != args.Slot)
                continue;

            StartFit(ent, args.Actor, (held, part));
            return;
        }

        _popup.PopupClient(Loc.GetString("pa-frame-popup-hold-part", ("slot", Loc.GetString(SlotKey(args.Slot)))), ent.Owner, args.Actor);
    }

    // PowerArmorEnergySystem blocks both ways while someone is inside, and says so.
    private void OnUiCore(Entity<PowerArmorFrameComponent> ent, ref PowerArmorCoreMessage args)
    {
        if (!_itemSlots.TryGetSlot(ent.Owner, PowerArmorFrameComponent.CoreSlot, out var slot))
            return;

        if (slot.HasItem)
        {
            _itemSlots.TryEjectToHands(ent.Owner, slot, args.Actor);
        }
        else if (!_itemSlots.TryInsertFromHand(ent.Owner, slot, args.Actor))
        {
            _popup.PopupClient(Loc.GetString("pa-frame-popup-hold-core"), ent.Owner, args.Actor);
            return;
        }

        SendUiState(ent);
    }

    private void OnUiDock(Entity<PowerArmorFrameComponent> ent, ref PowerArmorDockMessage args)
    {
        if (_vehicle.HasOperator(ent.Owner))
        {
            _popup.PopupClient(Loc.GetString("pa-frame-popup-piloted"), ent.Owner, args.Actor);
            return;
        }

        if (ent.Comp.DockedStation is { } docked)
            StartDock(args.Actor, ent, docked, true);
        else if (FindStation(ent) is { } station)
            StartDock(args.Actor, ent, station, false);
        else
            _popup.PopupClient(Loc.GetString("pa-frame-popup-no-station"), ent.Owner, args.Actor);
    }
}
