using Content.Shared.ActionBlocker;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Ranged; // #Cythisiax Fixed - MagazineAmmoProviderComponent lives in Content.Shared.Weapons.Ranged
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;

namespace Content.Shared._ft14.Weapons.GunKeys;

// #Cythisiax Edited - ported onto Wizden: key functions moved to GunKeyFunctions, mag goes to hands like alt-click eject, handlers predicted
// Keybinds for quick magazine eject (J) and bolt toggle (L) on the held gun.
public sealed partial class GunKeySystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;

    public override void Initialize()
    {
        base.Initialize();

        // outsidePrediction false like the other Wizden hand key handlers, so the client predicts the result
        CommandBinds.Builder
            .Bind(GunKeyFunctions.EjectMagazine,
                InputCmdHandler.FromDelegate(OnEjectMagazine, handle: false, outsidePrediction: false))
            .Bind(GunKeyFunctions.ToggleBoltAction,
                InputCmdHandler.FromDelegate(OnToggleBolt, handle: false, outsidePrediction: false))
            .Register<GunKeySystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<GunKeySystem>();
    }

    private void OnEjectMagazine(ICommonSession? session)
    {
        if (session?.AttachedEntity is not { } entity)
            return;

        if (!_hands.TryGetActiveItem(entity, out var heldItem))
            return;

        // Only eject if the held item is a gun with a magazine slot
        if (!HasComp<MagazineAmmoProviderComponent>(heldItem.Value))
            return;

        if (!_blocker.CanComplexInteract(entity))
            return;

        if (!_slots.TryGetSlot(heldItem.Value, SharedGunSystem.MagazineSlot, out var slot))
            return;

        _slots.TryEjectToHands(heldItem.Value, slot, entity);
    }

    private void OnToggleBolt(ICommonSession? session)
    {
        if (session?.AttachedEntity is not { } entity)
            return;

        if (!_hands.TryGetActiveItem(entity, out var heldItem))
            return;

        if (!TryComp<ChamberMagazineAmmoProviderComponent>(heldItem.Value, out var chamberComp))
            return;

        if (!_blocker.CanComplexInteract(entity))
            return;

        _gun.ToggleBolt(heldItem.Value, chamberComp, entity);
    }
}
