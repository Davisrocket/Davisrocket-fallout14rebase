using Content.Shared.Containers.ItemSlots;

namespace Content.Shared._ft14.Silicon;

/// <summary>
/// [Changed by MisfitsCrew/Operator] Protects a silicon's installed power cell from external ejection without
/// blocking unrelated interactions such as welding repairs.
/// </summary>
public sealed partial class SiliconSelfCellEjectOnlySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiliconSelfCellEjectOnlyComponent, ItemSlotEjectAttemptEvent>(OnSlotEjectAttempt);
    }

    private void OnSlotEjectAttempt(EntityUid uid, SiliconSelfCellEjectOnlyComponent component, ref ItemSlotEjectAttemptEvent args)
    {
        // [Changed by MisfitsCrew/Operator] Restrict only the configured cell slot and preserve self-service access.
        if (args.Slot.ID != component.SlotId || args.User == uid)
            return;

        // #Cythisiax Removed - the popup fired every time a right click menu or hover checked the slot and spammed players, the block itself stays
        args.Cancelled = true;
    }
}
