using Content.Shared.Movement.Systems;

namespace Content.Shared._ft14.C27;

public sealed partial class SharedZaxC27RepairModeSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ZaxC27RepairModeActiveComponent, RefreshMovementSpeedModifiersEvent>(OnActiveRefreshSpeed);
        SubscribeLocalEvent<ZaxC27RepairModeTransitionComponent, RefreshMovementSpeedModifiersEvent>(OnTransitionRefreshSpeed);
    }

    private void OnActiveRefreshSpeed(EntityUid uid, ZaxC27RepairModeActiveComponent component,
        RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(0f, 0f); // #Cythisiax Edited - Wizden has no speed-modifier immunity to bypass
    }

    private void OnTransitionRefreshSpeed(EntityUid uid, ZaxC27RepairModeTransitionComponent component,
        RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(0f, 0f); // #Cythisiax Edited - Wizden has no speed-modifier immunity to bypass
    }
}
