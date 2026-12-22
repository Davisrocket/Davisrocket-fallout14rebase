// License granted by JerryImMouse to Corvax Forge.
// Non-exclusive, non-transferable, perpetual license to use, distribute, and modify.
// All other rights reserved by JerryImMouse.
using Content.Shared._ft14.CameraFollow.Components;
using Content.Shared._ft14.CameraFollow.Events;
using Content.Shared._ft14.FollowDistance.Components;
using Content.Shared.Camera;
using Content.Shared.Hands;
using Robust.Shared.Network;

namespace Content.Shared._ft14.FollowDistance;
/// <summary>
/// System to set new max distance and back strength for <see cref="CameraFollowComponent"/>
/// </summary>
public sealed partial class FollowDistanceSystem : EntitySystem
{
    [Dependency] private Content.Shared.Actions.SharedActionsSystem _actionsSystem = default!; // #Cythisiax Edited - qualified: _ft14.Actions shadows it since the folder merge
    private EntityQuery<CameraRecoilComponent> _activeRecoil;
    private EntityQuery<EyeComponent> _activeEye;
    private EntityQuery<CameraFollowComponent> _activeCamera;

    public override void Initialize()
    {
        SubscribeLocalEvent<FollowDistanceComponent, HandSelectedEvent>(OnPickedUp);
        SubscribeLocalEvent<FollowDistanceComponent, HandDeselectedEvent>(OnDropped);
        SubscribeLocalEvent<CameraFollowComponent, ComponentRemove>(OnCameraFollowRemove);
        SubscribeLocalEvent<CameraFollowComponent, MapInitEvent>(OnCameraFollowInit);

        SubscribeLocalEvent<CameraFollowComponent, GetEyeOffsetEvent>(OnCameraRecoilGetEyeOffset);

        SubscribeAllEvent<ChangeCamOffsetEvent>(OnChangeOffset);

        _activeRecoil = GetEntityQuery<CameraRecoilComponent>();
        _activeEye = GetEntityQuery<EyeComponent>();
        _activeCamera = GetEntityQuery<CameraFollowComponent>();
    }

    private void OnChangeOffset(ChangeCamOffsetEvent msg, EntitySessionEventArgs args)
    {
        var plr = args.SenderSession.AttachedEntity;
        if(plr == null || !_activeCamera.TryComp(plr, out var cameraFollowComponent))
            return;
        cameraFollowComponent.Offset = msg.Offset;
        Dirty(plr.Value, cameraFollowComponent);
    }

    private void OnCameraRecoilGetEyeOffset(Entity<CameraFollowComponent> ent, ref GetEyeOffsetEvent arg)
    {
        if (!ent.Comp.Enabled || !_activeRecoil.TryComp(ent, out var recoil))
            return;

        arg.Offset = recoil.BaseOffset + recoil.CurrentKick + ent.Comp.Offset;
    }

    private void OnCameraFollowInit(EntityUid uid, CameraFollowComponent component, MapInitEvent args)
    {
        _actionsSystem.AddAction(uid, ref component.ActionEntity, component.Action);
    }

    private void OnCameraFollowRemove(EntityUid uid, CameraFollowComponent component, ComponentRemove args)
    {
        if(component.ActionEntity == null || TerminatingOrDeleted(component.ActionEntity.Value))
            return;
        _actionsSystem.RemoveAction(uid, component.ActionEntity);
    }

    private void OnPickedUp(EntityUid uid, FollowDistanceComponent followDistance, HandSelectedEvent args)
    {
        if (!_activeCamera.TryComp(args.User, out var camfollow) || !_activeEye.HasComp(args.User))
            return;

        camfollow.MaxDistance = followDistance.MaxDistance;
        camfollow.BackStrength = followDistance.BackStrength;
        //camfollow.Enabled = true;
        Dirty(args.User, camfollow);
    }

    private void OnDropped(EntityUid uid, FollowDistanceComponent followDistance, HandDeselectedEvent args)
    {
        if (!_activeCamera.TryComp(args.User, out var camfollow) || !_activeEye.HasComp(args.User))
            return;

        camfollow.MaxDistance = camfollow.DefaultMaxDistance;
        camfollow.BackStrength = camfollow.DefaultBackStrength;
        //camfollow.Enabled = false;
        Dirty(args.User, camfollow);
    }

}
