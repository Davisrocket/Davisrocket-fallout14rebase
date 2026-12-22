// #Cythisiax Added - moved out of Wizden's RechargeBasicEntityAmmoSystem.cs unchanged
using Content.Shared.Examine;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared.Weapons.Ranged.Systems;

public sealed partial class RechargeBasicEntityAmmoSystem
{
    // #Cythisiax Added - ported from the fork
    private bool IsAttachedToDeadMob(EntityUid uid)
    {
        var current = uid;
        while (current.IsValid())
        {
            if (TryComp<MobStateComponent>(current, out var mobState) && _mobState.IsDead(current, mobState))
                return true;

            current = Transform(current).ParentUid;
        }

        return false;
    }
}
