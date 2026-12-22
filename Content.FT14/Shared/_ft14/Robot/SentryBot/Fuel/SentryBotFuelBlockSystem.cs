// #Cythisiax Added - stops the Sentry Bot firing and slows it down while its fusion core is empty
// #Cythisiax Edited - also counts a core that was pulled out as empty, not only a drained one
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._ft14.Robot.SentryBot.Fuel;

public sealed partial class SentryBotFuelBlockSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SentryBotFuelComponent, AttemptShootEvent>(OnAttemptShoot);
        SubscribeLocalEvent<SentryBotFuelComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    // #Cythisiax Added - shared check used by the guns, the speed and the missile launch
    /// <summary>
    /// True when the bot has no usable fusion core, either drained or taken out of the cell slot.
    /// The slot is checked straight away so a removed core locks the guns even if the cell events lag behind.
    /// </summary>
    public bool IsOffline(EntityUid uid, SentryBotFuelComponent comp)
    {
        if (comp.Empty)
            return true;

        // Logs nothing on purpose, a bot without item slots is treated as having no core
        if (!TryComp<ItemSlotsComponent>(uid, out var slots)
            || !_itemSlots.TryGetSlot((uid, slots), comp.CellSlotId, out var slot))
            return true;

        return !slot.HasItem;
    }

    private void OnAttemptShoot(EntityUid uid, SentryBotFuelComponent comp, ref AttemptShootEvent args) // #Cythisiax Edited - uses IsOffline
    {
        if (!IsOffline(uid, comp))
            return;

        args.Cancelled = true;
        args.Message = Loc.GetString("sentrybot-fuel-cannot-fire");
    }

    private void OnRefreshSpeed(EntityUid uid, SentryBotFuelComponent comp, RefreshMovementSpeedModifiersEvent args) // #Cythisiax Edited - uses IsOffline
    {
        if (!IsOffline(uid, comp))
            return;

        args.ModifySpeed(comp.EmptySpeedMultiplier);
    }
}
