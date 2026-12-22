using Content.Shared._ft14.Overlays.Switchable;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;
using Robust.Shared.Network;

namespace Content.Shared._ft14.IntegratedNightVision;

/// <summary>
/// Ties a helmet's night vision to a matching armor piece. Night vision can only stay on while the
/// wearer has the matching armor equipped in the outer clothing slot.
/// </summary>
public sealed partial class IntegratedNightVisionSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IntegratedNightVisionHelmetComponent, GotEquippedEvent>(OnHelmetEquipped);
        SubscribeLocalEvent<IntegratedNightVisionHelmetComponent, GotUnequippedEvent>(OnHelmetUnequipped);

        // #Cythisiax Fixed - the helmets use the fork's switchable night vision, not Wizden's, so the armor check never ran.
        // Runs after the toggle and reverts it when the armor is missing.
        SubscribeLocalEvent<IntegratedNightVisionHelmetComponent, ToggleSwitchableNightVisionEvent>(OnToggle,
            after: new[] { typeof(SharedSwitchableNightVisionSystem) });

        SubscribeLocalEvent<IntegratedNightVisionArmorComponent, GotEquippedEvent>(OnArmorEquipped);
        SubscribeLocalEvent<IntegratedNightVisionArmorComponent, GotUnequippedEvent>(OnArmorUnequipped);
    }

    private bool WearerHasMatchingArmor(EntityUid wearer, string setId)
    {
        return _inventory.TryGetSlotEntity(wearer, "outerClothing", out var outer)
               && TryComp<IntegratedNightVisionArmorComponent>(outer, out var armor)
               && armor.SetId == setId;
    }

    private void ForceNightVisionOff(EntityUid helmetUid, EntityUid wearer)
    {
        if (!TryComp<SwitchableNightVisionComponent>(helmetUid, out var nv) || !nv.IsActive)
            return;

        nv.IsActive = false;
        Dirty(helmetUid, nv);
        var ev = new SwitchableOverlayToggledEvent(wearer, false);
        RaiseLocalEvent(helmetUid, ref ev);
    }

    private void OnHelmetEquipped(EntityUid uid, IntegratedNightVisionHelmetComponent comp, GotEquippedEvent args)
    {
        comp.Wearer = args.EquipTarget;
    }

    private void OnHelmetUnequipped(EntityUid uid, IntegratedNightVisionHelmetComponent comp, GotUnequippedEvent args)
    {
        ForceNightVisionOff(uid, args.EquipTarget);
        comp.Wearer = null;
    }

    private void OnToggle(EntityUid uid, IntegratedNightVisionHelmetComponent comp, ToggleSwitchableNightVisionEvent args)
    {
        if (comp.Wearer is not { } wearer
            || !TryComp<SwitchableNightVisionComponent>(uid, out var nv)
            || !nv.IsActive
            || WearerHasMatchingArmor(wearer, comp.SetId))
            return;

        ForceNightVisionOff(uid, wearer);

        if (_net.IsServer)
            _popup.PopupEntity(Loc.GetString("integrated-night-vision-requires-armor"), wearer, wearer);
    }

    private void OnArmorEquipped(EntityUid uid, IntegratedNightVisionArmorComponent comp, GotEquippedEvent args)
    {
        if (!_inventory.TryGetSlotEntity(args.EquipTarget, "head", out var helmet)
            || !TryComp<IntegratedNightVisionHelmetComponent>(helmet, out var helmetComp)
            || helmetComp.SetId != comp.SetId)
            return;

        helmetComp.Wearer = args.EquipTarget;
    }

    private void OnArmorUnequipped(EntityUid uid, IntegratedNightVisionArmorComponent comp, GotUnequippedEvent args)
    {
        if (!_inventory.TryGetSlotEntity(args.EquipTarget, "head", out var helmet)
            || !TryComp<IntegratedNightVisionHelmetComponent>(helmet, out var helmetComp)
            || helmetComp.SetId != comp.SetId)
            return;

        ForceNightVisionOff(helmet.Value, args.EquipTarget);
    }
}
