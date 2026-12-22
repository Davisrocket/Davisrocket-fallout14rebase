// #Cythisiax Added - the fork's global 135% speed cap, so chems, Warcry and traits cannot stack without limit.
using Content.Shared._ft14.Mountable.Components;

namespace Content.Shared.Movement.Systems;

public sealed partial class MovementSpeedModifierSystem
{
    private const float F14MaxSpeedModifier = 1.35f;

    private void ApplyF14SpeedCap(EntityUid uid, RefreshMovementSpeedModifiersEvent ev)
    {
        // Mounts are meant to be faster than that.
        if (HasComp<MountableComponent>(uid))
            return;

        if (ev.WalkSpeedModifier > F14MaxSpeedModifier)
            ev.ModifySpeed(F14MaxSpeedModifier / ev.WalkSpeedModifier, 1f);

        if (ev.SprintSpeedModifier > F14MaxSpeedModifier)
            ev.ModifySpeed(1f, F14MaxSpeedModifier / ev.SprintSpeedModifier);
    }
}
