// #Cythisiax Added - ported from fork Content.Server/Warps/WarperSystem.cs
// Omitted for now (their systems are not in the target yet): the Misfits side-map wake (SideMapSystem),
// and the mech pilot redirect (MechPilotComponent). Recruited followers travel with their commander.
using Content.Server._ft14.NPC.Followers;
using Content.Shared._ft14.NPC;
using Content.Shared._ft14.NPC.Components;
using Content.Shared.Examine;
using Content.Shared.Mobs.Systems;
using Content.Shared.Ghost.Components;
using Content.Shared.Interaction;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using System.Numerics;

namespace Content.Server.Warps;

public sealed partial class WarperSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popupSystem = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _sharedTransform = default!;
    [Dependency] private PullingSystem _pullingSystem = default!;
    [Dependency] private FollowerSystem _followers = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<WarperComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<WarperComponent, ActivateInWorldEvent>(OnActivateInWorld);
        SubscribeLocalEvent<WarperComponent, ExaminedEvent>(OnExamined);
    }

    private void OnInteractHand(EntityUid uid, WarperComponent component, InteractHandEvent args)
    {
        TryWarpUser(uid, component, args.User, args.Target);
    }

    private void OnActivateInWorld(EntityUid uid, WarperComponent component, ActivateInWorldEvent args)
    {
        // Hotkey world activation so E triggers ladder warps too.
        if (TryWarpUser(uid, component, args.User, args.Target))
            args.Handled = true;
    }

    private void OnExamined(EntityUid uid, WarperComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (!TryComp(args.Examiner, out GhostComponent? ghost) || ghost.CanGhostInteract)
            return;

        // Regular ghosts cannot hand-interact, so let close-range examine traverse ladders.
        TryWarpUser(uid, component, args.Examiner, uid);
    }

    private bool TryWarpUser(EntityUid uid, WarperComponent component, EntityUid user, EntityUid target)
    {
        if (component.ID is null)
        {
            Log.Debug("Warper has no destination");
            _popupSystem.PopupClient(Loc.GetString("warper-goes-nowhere", ("warper", target)), target, user);
            return false;
        }

        var dest = FindWarpPoint(component.ID);
        if (dest is null)
        {
            Log.Debug($"Warp destination '{component.ID}' not found");
            _popupSystem.PopupClient(Loc.GetString("warper-goes-nowhere", ("warper", target)), target, user);
            return false;
        }

        if (!HasComp<TransformComponent>(dest.Value))
        {
            Log.Debug($"Warp destination '{component.ID}' has no transform");
            _popupSystem.PopupClient(Loc.GetString("warper-goes-nowhere", ("warper", target)), target, user);
            return false;
        }

        // The move itself lives in WarpEntityTo so the bunker tunnel teleporter can reuse it.
        if (WarpEntityTo(user, dest.Value))
            return true;

        Log.Debug($"Player tried to warp to '{component.ID}', which is not on a running map");
        _popupSystem.PopupClient(Loc.GetString("warper-goes-nowhere", ("warper", target)), target, user);
        return false;
    }

    /// <summary>
    /// Finds a warp destination by its unique ID. Paused entities are included, as in the fork.
    /// </summary>
    private EntityUid? FindWarpPoint(string id)
    {
        // Fork maps and bunker saves keep the landing id on WarpPoint itself
        var points = AllEntityQuery<Content.Shared.Warps.WarpPointComponent>();
        while (points.MoveNext(out var uid, out var point))
        {
            if (point.ID == id)
                return uid;
        }

        var query = AllEntityQuery<WarpPointIdComponent>();
        while (query.MoveNext(out var uid, out var warp))
        {
            if (warp.ID == id)
                return uid;
        }

        return null;
    }

    /// <summary>
    /// Moves a user onto a destination entity, bringing whatever they are pulling along and
    /// killing their velocity so they do not slide on arrival.
    /// </summary>
    /// <returns>
    /// False if the destination has no transform, or its map is not running and the user is not an
    /// admin ghost.
    /// </returns>
    public bool WarpEntityTo(EntityUid user, EntityUid destination)
    {
        if (!TryComp(destination, out TransformComponent? destXform))
            return false;

        // Check that the destination map is initialized and return unless in aghost mode.
        var destMap = destXform.MapID;
        if (!_mapSystem.MapExists(destMap) || !_mapSystem.IsInitialized(destMap) || _mapSystem.IsPaused(destMap))
        {
            // #Cythisiax Fixed - normal ghosts reach here through examine too, only an admin ghost (CanGhostInteract) bypasses.
            if (!TryComp(user, out GhostComponent? userGhost) || !userGhost.CanGhostInteract)
                return false;
        }

        // #Cythisiax Fixed - someone in power armour goes with their frame, moving only them pulled them out of it
        var warpEntity = _pullingSystem.GetPullBody(user);

        if (TryComp(warpEntity, out PullerComponent? puller) && puller.Pulling != null)
        {
            var pullerItem = puller.Pulling.Value;
            _sharedTransform.SetCoordinates(pullerItem, destXform.Coordinates);
            _sharedTransform.AttachToGridOrMap(pullerItem);
            _sharedTransform.SetCoordinates(warpEntity, destXform.Coordinates);
            _sharedTransform.AttachToGridOrMap(warpEntity);
            _pullingSystem.TryStartPull(warpEntity, pullerItem); // Throws a client error, not critical but unpleasant.
        }
        else
        {
            _sharedTransform.SetCoordinates(warpEntity, destXform.Coordinates);
            _sharedTransform.AttachToGridOrMap(warpEntity);
        }

        if (HasComp<PhysicsComponent>(warpEntity))
        {
            _physics.SetLinearVelocity(warpEntity, Vector2.Zero);
        }

        // Recruited followers come along, unless told to hold position.
        if (HasComp<FollowerCommanderComponent>(user))
        {
            var followerQuery = EntityQueryEnumerator<RecruitedFollowerComponent>();
            while (followerQuery.MoveNext(out var follower, out var recruited))
            {
                if (recruited.Commander != user)
                    continue;
                if (recruited.Order == FollowerOrderType.HoldPosition && !recruited.WasAutoHeld)
                    continue;
                if (!_mobState.IsAlive(follower))
                    continue;

                _sharedTransform.SetCoordinates(follower, destXform.Coordinates);
                _sharedTransform.AttachToGridOrMap(follower);
                if (HasComp<PhysicsComponent>(follower))
                    _physics.SetLinearVelocity(follower, Vector2.Zero);
                _followers.OnFollowerWarped(follower);
            }
        }

        return true;
    }
}
