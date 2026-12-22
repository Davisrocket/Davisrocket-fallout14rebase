using Content.Shared.Body.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared.Body.Systems;

// #Cythisiax Added - bleeding and gibbing leave blood splatter decals on the floor, like live
public sealed partial class BloodstreamSystem
{
    private static readonly EntProtoId BloodSplatters = "MisfitsBloodSplatters";
    private static readonly EntProtoId MinorBloodSplatters = "MisfitsMinorBloodSplatters";
    private static readonly EntProtoId GibBloodSplatters = "MisfitsGibBloodSplatters";

    /// <summary>
    /// Bleeding less than this in one go leaves no mark.
    /// </summary>
    private static readonly FixedPoint2 MinSplatterVolume = 0.5f;

    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private void SpawnBleedSplatter(Entity<BloodstreamComponent> ent, FixedPoint2 volume)
    {
        if (volume < MinSplatterVolume)
            return;

        SpawnBloodEffect(ent, volume >= ent.Comp.BleedPuddleThreshold ? BloodSplatters : MinorBloodSplatters);
    }

    private void SpawnBloodEffect(EntityUid uid, EntProtoId effect)
    {
        // the splatters are decals, which only the server can place
        if (_net.IsClient || Transform(uid).GridUid == null)
            return;

        // grid coordinates, so someone in a locker or on a mount bleeds where they really are
        Spawn(effect, _transform.GetMoverCoordinates(uid));
    }
}
