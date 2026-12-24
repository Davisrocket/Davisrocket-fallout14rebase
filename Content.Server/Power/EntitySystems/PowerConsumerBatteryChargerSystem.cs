using Content.Server.Power.Components;
using Content.Shared.Power.Components;

namespace Content.Server.Power.EntitySystems;

public sealed partial class PowerConsumerBatteryChargerSystem : EntitySystem
{
    [Dependency] private BatterySystem _battery = null!;

    public override void Update(float frameTime)
    {
        // #Cythisiax Edited - start from the rare component, not from everything that uses power
        var query = EntityQueryEnumerator<PowerConsumerBatteryChargerComponent, PowerConsumerComponent, BatteryComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var batteryCharger, out var powerConsumer, out _, out var transformComp))
        {
            if (!transformComp.Anchored)
                continue;

            var powerConsumed = powerConsumer.ReceivedPower * frameTime;
            _battery.ChangeCharge(uid, powerConsumed * batteryCharger.Efficiency);
        }
    }
}
