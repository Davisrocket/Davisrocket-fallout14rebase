// #Cythisiax Added - mount rules the fork had inline in the buckle system.
using Content.Shared._ft14.Buckle;
using Content.Shared._ft14.Mountable.Components;
using Content.Shared._ft14.Vehicles;
using Content.Shared.Buckle.Components;

namespace Content.Shared.Buckle;

public abstract partial class SharedBuckleSystem
{
    /// <summary>
    ///     These straps seat their occupant away from the strap's buckle offset on purpose,
    ///     so the position drift check must not unbuckle them.
    /// </summary>
    private bool HasManagedSeatPosition(EntityUid strap)
    {
        return HasComp<MountableComponent>(strap) || HasComp<DirectionalBuckleOffsetComponent>(strap);
    }

    /// <summary>
    ///     Riders sit offset from their mount, so only the mount's body should collide with walls and mobs.
    ///     Non-hard contacts still hit the rider.
    /// </summary>
    private bool IsRiderHardContact(BuckleComponent buckle, bool ourHard, bool otherHard)
    {
        return ourHard && otherHard && buckle.BuckledTo is { } strap &&
               (HasComp<MountableComponent>(strap) || HasComp<LandVehicleComponent>(strap));
    }
}
