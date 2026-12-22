// #Cythisiax Added - Power armour frame: seals the frame's container air while climate control is on.
using Content.Server.Atmos.Components;
using Content.Shared._ft14.PowerArmor.Frame;

namespace Content.Server._ft14.PowerArmor.Frame;

/// <summary>
/// Server half of climate control. The frame's Wizden ContainerAir starts unsealed (like a Wizden mech); while climate
/// control is on it is sealed, so the pilot breathes the cabin air that the AirIntake and AirFilter on the frame keep
/// topped up instead of the outside air.
/// </summary>
public sealed partial class PowerArmorClimateSealSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PowerArmorFrameComponent, PowerArmorClimateChangedEvent>(OnClimateChanged);
    }

    private void OnClimateChanged(EntityUid uid, PowerArmorFrameComponent comp, ref PowerArmorClimateChangedEvent args)
    {
        if (!TryComp<ContainerAirComponent>(uid, out var air))
            return;

        // #Cythisiax Edited - Wizden restricts ContainerAirComponent writes to ContainerAirSystem and gives no setter; this one flag is the whole seal
#pragma warning disable RA0002
        air.Airtight = args.On;
#pragma warning restore RA0002
    }
}
