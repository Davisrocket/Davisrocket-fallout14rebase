// #Cythisiax Added - someone in power armour pulls things with the frame, because they sit inside it themselves.
using Content.Shared._ft14.PowerArmor.Frame;

namespace Content.Shared.Movement.Pulling.Systems;

public sealed partial class PullingSystem
{
    /// <summary>
    /// The body that stands in the world for this user: their power armour frame while they pilot one, else themselves.
    /// </summary>
    public EntityUid GetPullBody(EntityUid user)
    {
        return TryComp<PowerArmorPilotComponent>(user, out var pilot) && pilot.Frame is { } frame && Exists(frame)
            ? frame
            : user;
    }
}
