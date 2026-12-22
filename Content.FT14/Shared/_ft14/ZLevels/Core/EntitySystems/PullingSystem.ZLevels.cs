// #Cythisiax Added - pull joint hand-off for z-level moves. CMU (ColonialMarines14 @ 6b9050983c) adds these two
// methods straight into Wizden's PullingSystem; here they are a partial so the Wizden file stays untouched.
// Simplified to Wizden's single per-pullable joint id (CMU switched to per-pair ids). See ATTRIBUTION.md.
using Content.Shared.Movement.Pulling.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;

namespace Content.Shared.Movement.Pulling.Systems;

public sealed partial class PullingSystem
{
    /// <summary>
    /// Drops the pull joint but keeps the pull itself, so both ends can be moved to another map.
    /// Call <see cref="TryRefreshPullJointForTransfer"/> once both have arrived.
    /// </summary>
    public bool TryDetachPullJointForTransfer(EntityUid pullerUid, EntityUid pullableUid,
        PullerComponent? pullerComp = null,
        PullableComponent? pullableComp = null)
    {
        if (!ResolveActivePullRelationship(pullerUid, pullableUid, ref pullerComp, ref pullableComp))
            return false;

        if (_timing.ApplyingState)
            return true;

        if (pullableComp!.PullJointId is not { } pullJointId)
            return true;

        // Clear the id first so OnJointRemoved does not treat this as the pull breaking.
        pullableComp.PullJointId = null;
        _joints.RemoveJoint(pullableUid, pullJointId);
        Dirty(pullableUid, pullableComp);
        return true;
    }

    /// <summary>
    /// Rebuilds the pull joint after <see cref="TryDetachPullJointForTransfer"/>, once both ends share a map.
    /// </summary>
    public bool TryRefreshPullJointForTransfer(EntityUid pullerUid, EntityUid pullableUid,
        PullerComponent? pullerComp = null,
        PullableComponent? pullableComp = null)
    {
        if (!ResolveActivePullRelationship(pullerUid, pullableUid, ref pullerComp, ref pullableComp))
            return false;

        var pullerMap = Transform(pullerUid).MapID;
        if (pullerMap == MapId.Nullspace || pullerMap != Transform(pullableUid).MapID)
            return false;

        var pullJointId = $"pull-joint-{GetNetEntity(pullableUid)}";

        if (_timing.ApplyingState)
        {
            pullableComp!.PullJointId = pullJointId;
            return true;
        }

        if (pullableComp!.PullJointId is { } oldJointId)
        {
            pullableComp.PullJointId = null;
            _joints.RemoveJoint(pullableUid, oldJointId);
        }

        if (!TryComp(pullerUid, out PhysicsComponent? pullerPhysics) ||
            !TryComp(pullableUid, out PhysicsComponent? pullablePhysics))
        {
            return false;
        }

        pullableComp.PullJointId = pullJointId;
        var joint = _joints.CreateDistanceJoint(pullableUid, pullerUid,
            pullablePhysics.LocalCenter, pullerPhysics.LocalCenter,
            id: pullJointId);
        joint.CollideConnected = false;
        joint.MaxLength = joint.Length + 0.15f;
        joint.MinLength = 0f;
        joint.Stiffness = 0f;

        _physics.SetFixedRotation(pullableUid, pullableComp.FixedRotationOnPull, body: pullablePhysics);
        EnsureComp<ActivePullerComponent>(pullerUid);

        Dirty(pullerUid, pullerComp!);
        Dirty(pullableUid, pullableComp);
        return true;
    }

    private bool ResolveActivePullRelationship(EntityUid pullerUid,
        EntityUid pullableUid,
        ref PullerComponent? pullerComp,
        ref PullableComponent? pullableComp)
    {
        return Resolve(pullerUid, ref pullerComp, false) &&
               Resolve(pullableUid, ref pullableComp, false) &&
               pullerComp.Pulling == pullableUid &&
               pullableComp.Puller == pullerUid;
    }
}
