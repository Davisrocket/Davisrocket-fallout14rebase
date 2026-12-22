// #Cythisiax Added - admins click AI mobs around as an aghost and they walk there
using Content.Server.Administration.Managers;
using Content.Server._ft14.NPC.Followers;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared._ft14.NPC.Routes;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Administration;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Server.Administration.Logs;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Server.GameStates;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

using Content.Shared.Damage.Components;

namespace Content.Server._ft14.NPC.Routes;

/// <summary>
/// Walks AI mobs along paths that admins click out for them.
///
/// How it fits together. As an aghost the admin left clicks a mob to pick it, right clicks the ground to send it
/// there, and Ctrl right clicks to add more stops after that. The client sends those clicks here, this system checks
/// the admin is allowed, and puts the spots on the mob.
///
/// The mob's AI has a low priority march step sitting under its fight steps. That step just walks to whatever
/// spot is in the RouteTarget slot of the mob's AI memory. This system keeps that slot pointed at the next spot and
/// moves it on once the mob gets close. Because the march step is below combat, a mob with someone to shoot always
/// fights first and picks the march back up once the fight is over. At the last spot it holds and walks back if pulled off.
///
/// Sleeping mobs. Far away AI normally dozes off to save the server. A mob that still has somewhere to walk is kept
/// awake so it really gets there. Once it holds at the end it naps like any other mob.
///
/// Seeing them from far away. Normally the game only sends a player the things near their screen, so a picked mob
/// that walked off screen used to vanish for the admin along with its lines. While a mob is picked the server keeps
/// sending it, and whatever it's attacking or following, to that admin no matter how far away it gets.
/// </summary>
public sealed partial class NPCRouteSystem : EntitySystem
{
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private PowerArmorTargetSystem _powerArmor = default!;

    /// <summary>
    /// AI memory slot holding the spot the mob is walking to. The HTN march step reads this.
    /// </summary>
    public const string TargetKey = "RouteTarget";

    /// <summary>
    /// AI memory slot holding how close counts as there.
    /// </summary>
    public const string RangeKey = "RouteArriveRange";

    /// <summary>
    /// AI memory slot holding what the mob was told to attack. The HTN attack step reads this.
    /// </summary>
    public const string AttackKey = "OrderAttackTarget";

    /// <summary>
    /// AI memory slot holding where that target is, stuck to the target so it follows it around.
    /// </summary>
    public const string AttackCoordsKey = "OrderAttackCoordinates";

    // Same admin rights as the aghost command
    private const AdminFlags RequiredFlag = AdminFlags.Admin;

    // A path can't get longer than this, just to keep a stuck Ctrl click from piling up junk
    private const int MaxWaypoints = 64;

    // Most mobs one click can boss around, so a huge drag box can't stall the server
    private const int MaxMobsPerOrder = 100;

    // Checking twice a second is plenty for walking mobs and keeps the cost tiny
    private static readonly TimeSpan CheckDelay = TimeSpan.FromSeconds(0.5);

    // Extra slack on top of the arrive range so the spot still counts when the walk stops just short
    private const float ArriveSlack = 0.75f;

    private TimeSpan _nextCheck;

    // The mobs each admin has picked right now
    private readonly Dictionary<ICommonSession, HashSet<EntityUid>> _picked = new();

    // What we're currently sending each admin from far away, the picked mobs plus their targets
    private readonly Dictionary<ICommonSession, HashSet<EntityUid>> _sent = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NPCRouteFollowerComponent, ComponentShutdown>(OnFollowerShutdown);

        SubscribeNetworkEvent<NPCOrderSelectRequestEvent>(OnSelectRequest);
        SubscribeNetworkEvent<NPCOrderMoveRequestEvent>(OnMoveRequest);
        SubscribeNetworkEvent<NPCOrderClearRequestEvent>(OnClearRequest);
        SubscribeNetworkEvent<NPCOrderAttackRequestEvent>(OnAttackRequest);
        SubscribeNetworkEvent<NPCOrderFollowRequestEvent>(OnFollowRequest);
        SubscribeNetworkEvent<NPCOrderReleaseRequestEvent>(OnReleaseRequest);
    }

    #region Admin clicks

    private void OnSelectRequest(NPCOrderSelectRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!CanOrder(args.SenderSession))
            return;

        var states = new List<NPCOrderMobState>();
        var picked = _picked.GetOrNew(args.SenderSession);
        foreach (var netMob in Cap(ev.Mobs))
        {
            var mob = GetEntity(netMob);
            var ok = IsAiMob(mob);
            states.Add(MakeState(mob, ok));

            if (ok && picked.Count < MaxMobsPerOrder)
                picked.Add(mob);
        }

        RefreshSent(args.SenderSession);
        RaiseNetworkEvent(new NPCOrderStateEvent(states), args.SenderSession);
    }

    private void OnReleaseRequest(NPCOrderReleaseRequestEvent ev, EntitySessionEventArgs args)
    {
        // Letting go is always fine, even if the admin lost their rights in the meantime
        if (!_picked.TryGetValue(args.SenderSession, out var picked))
            return;

        foreach (var netMob in Cap(ev.Mobs))
        {
            picked.Remove(GetEntity(netMob));
        }

        RefreshSent(args.SenderSession);
    }

    private void OnMoveRequest(NPCOrderMoveRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!CanOrder(args.SenderSession) || ev.Mobs.Count != ev.Targets.Count)
            return;

        var states = new List<NPCOrderMobState>();
        var ordered = 0;
        var count = Math.Min(ev.Mobs.Count, MaxMobsPerOrder);

        for (var i = 0; i < count; i++)
        {
            var mob = GetEntity(ev.Mobs[i]);
            if (!IsAiMob(mob))
            {
                states.Add(MakeState(mob, false));
                continue;
            }

            var target = GetCoordinates(ev.Targets[i]);
            if (target.IsValid(EntityManager) && _transform.GetMapId(target) == Transform(mob).MapID)
            {
                // Hang the spot off the grid or map under it, not off whatever got clicked, so it stays put
                var mapTarget = _transform.ToMapCoordinates(target);
                target = _map.TryFindGridAt(mapTarget, out var gridUid, out _)
                    ? _transform.ToCoordinates(gridUid, mapTarget)
                    : _transform.ToCoordinates(mapTarget);

                var done = ev.Append
                    ? AddWaypoint(mob, target)
                    : SetPath(mob, new List<EntityCoordinates> { target });

                if (done)
                    ordered++;
            }

            states.Add(MakeState(mob, true));
        }

        if (ordered > 0)
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{args.SenderSession:actor} ordered {ordered} AI mobs to walk somewhere{(ev.Append ? " after their other stops" : "")}, first one {ToPrettyString(GetEntity(ev.Mobs[0])):mob}");
        }

        RaiseNetworkEvent(new NPCOrderStateEvent(states), args.SenderSession);
    }

    private void OnClearRequest(NPCOrderClearRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!CanOrder(args.SenderSession))
            return;

        var states = new List<NPCOrderMobState>();
        var cleared = 0;
        foreach (var netMob in Cap(ev.Mobs))
        {
            var mob = GetEntity(netMob);
            if (ClearPath(mob))
                cleared++;

            states.Add(MakeState(mob, IsAiMob(mob)));
        }

        if (cleared > 0)
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{args.SenderSession:actor} cleared the orders of {cleared} AI mobs");
        }

        RaiseNetworkEvent(new NPCOrderStateEvent(states), args.SenderSession);
    }

    private void OnAttackRequest(NPCOrderAttackRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!CanOrder(args.SenderSession))
            return;

        var target = GetEntity(ev.Target);
        if (!CanAttack(target))
            return;

        var states = new List<NPCOrderMobState>();
        var ordered = 0;
        foreach (var netMob in Cap(ev.Mobs))
        {
            var mob = GetEntity(netMob);
            if (!IsAiMob(mob))
            {
                states.Add(MakeState(mob, false));
                continue;
            }

            if (mob != target && Transform(mob).MapID == Transform(target).MapID && SetAttack(mob, target))
                ordered++;

            states.Add(MakeState(mob, true));
        }

        if (ordered > 0)
        {
            _adminLog.Add(LogType.Action, LogImpact.Medium,
                $"{args.SenderSession:actor} ordered {ordered} AI mobs to attack {ToPrettyString(target):target}");
        }

        RaiseNetworkEvent(new NPCOrderStateEvent(states), args.SenderSession);
    }

    private void OnFollowRequest(NPCOrderFollowRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!CanOrder(args.SenderSession))
            return;

        var target = GetEntity(ev.Target);
        if (!CanFollow(target))
            return;

        var states = new List<NPCOrderMobState>();
        var ordered = 0;
        foreach (var netMob in Cap(ev.Mobs))
        {
            var mob = GetEntity(netMob);
            if (!IsAiMob(mob))
            {
                states.Add(MakeState(mob, false));
                continue;
            }

            if (mob != target && Transform(mob).MapID == Transform(target).MapID && SetFollow(mob, target))
                ordered++;

            states.Add(MakeState(mob, true));
        }

        if (ordered > 0)
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{args.SenderSession:actor} ordered {ordered} AI mobs to follow {ToPrettyString(target):target}");
        }

        RefreshSent(args.SenderSession);
        RaiseNetworkEvent(new NPCOrderStateEvent(states), args.SenderSession);
    }

    private static IEnumerable<NetEntity> Cap(List<NetEntity> mobs)
    {
        return mobs.Count > MaxMobsPerOrder ? mobs.GetRange(0, MaxMobsPerOrder) : mobs;
    }

    private bool CanOrder(ICommonSession session)
    {
        return _admin.HasAdminFlag(session, RequiredFlag);
    }

    private bool IsAiMob(EntityUid mob)
    {
        return Exists(mob) && HasComp<HTNComponent>(mob) && !HasComp<ActorComponent>(mob);
    }

    private NPCOrderMobState MakeState(EntityUid mob, bool ok)
    {
        var path = new List<NetCoordinates>();
        NPCRouteFollowerComponent? follower = null;
        if (ok && TryComp(mob, out follower))
        {
            for (var i = follower.Index; i < follower.Waypoints.Count; i++)
            {
                path.Add(GetNetCoordinates(follower.Waypoints[i]));
            }
        }

        NetEntity? attack = null;
        if (ok && follower?.AttackTarget is { } target && Exists(target))
            attack = GetNetEntity(target);

        NetEntity? follow = null;
        if (ok && follower?.FollowTarget is { } lead && Exists(lead))
            follow = GetNetEntity(lead);

        return new NPCOrderMobState(GetNetEntity(mob), ok, path, attack, follow);
    }

    #endregion

    #region Public API

    /// <summary>
    /// Replaces the mob's path with these spots and sends it off straight away.
    /// Returns false if the mob has no HTN AI to walk with.
    /// </summary>
    public bool SetPath(EntityUid mob, List<EntityCoordinates> waypoints)
    {
        if (!TryComp<HTNComponent>(mob, out var htn) || waypoints.Count == 0)
            return false;

        var follower = EnsureComp<NPCRouteFollowerComponent>(mob);
        follower.Waypoints.Clear();
        follower.Waypoints.AddRange(waypoints.Count > MaxWaypoints ? waypoints.GetRange(0, MaxWaypoints) : waypoints);
        follower.Index = 0;
        follower.Finished = false;

        // A fresh walk order calls off any attack or follow
        follower.AttackTarget = null;
        follower.FollowTarget = null;
        htn.Blackboard.Remove<EntityUid>(AttackKey);
        htn.Blackboard.Remove<EntityCoordinates>(AttackCoordsKey);

        UpdateFollower(mob, follower, htn, Transform(mob));

        // Drop whatever it's doing so it turns around right away
        Interrupt(htn);
        return true;
    }

    /// <summary>
    /// Puts one more spot on the end of the mob's path. A mob already holding at the end sets off again.
    /// </summary>
    public bool AddWaypoint(EntityUid mob, EntityCoordinates waypoint)
    {
        if (!TryComp<HTNComponent>(mob, out var htn))
            return false;

        // A mob only attacking keeps its attack and gets this as its first stop for afterwards
        if (!TryComp<NPCRouteFollowerComponent>(mob, out var follower) ||
            follower.Waypoints.Count == 0 && follower.AttackTarget == null)
            return SetPath(mob, new List<EntityCoordinates> { waypoint });

        if (follower.Waypoints.Count >= MaxWaypoints)
            return false;

        follower.Waypoints.Add(waypoint);

        if (follower.Finished)
        {
            follower.Finished = false;
            follower.Index = follower.Waypoints.Count - 1;
        }

        UpdateFollower(mob, follower, htn, Transform(mob));
        return true;
    }

    /// <summary>
    /// Sends the mob after the target and drops its old path. It goes back to normal once the target is down or gone.
    /// Returns false if the mob has no HTN AI or the target can't be hurt.
    /// </summary>
    public bool SetAttack(EntityUid mob, EntityUid target)
    {
        if (!TryComp<HTNComponent>(mob, out var htn) || !CanAttack(target))
            return false;

        var follower = EnsureComp<NPCRouteFollowerComponent>(mob);
        follower.Waypoints.Clear();
        follower.Index = 0;
        follower.Finished = false;
        follower.AttackTarget = target;
        follower.FollowTarget = null;
        htn.Blackboard.Remove<EntityCoordinates>(TargetKey);

        UpdateFollower(mob, follower, htn, Transform(mob));
        Interrupt(htn);
        return true;
    }

    /// <summary>
    /// Has the mob tag along after the target and drops its old path and attack.
    /// It keeps following until it gets a new order or the target is gone.
    /// Returns false if the mob has no HTN AI or the target can't be followed.
    /// </summary>
    public bool SetFollow(EntityUid mob, EntityUid target)
    {
        // #Cythisiax Added - a recruited follower already has a player's order driving its HTN; don't fight over it
        if (HasComp<RecruitedFollowerComponent>(mob))
            return false;

        if (!TryComp<HTNComponent>(mob, out var htn) || !CanFollow(target))
            return false;

        var follower = EnsureComp<NPCRouteFollowerComponent>(mob);
        follower.Waypoints.Clear();
        follower.Index = 0;
        follower.Finished = false;
        follower.AttackTarget = null;
        follower.FollowTarget = target;
        htn.Blackboard.Remove<EntityUid>(AttackKey);
        htn.Blackboard.Remove<EntityCoordinates>(AttackCoordsKey);

        UpdateFollower(mob, follower, htn, Transform(mob));
        Interrupt(htn);
        return true;
    }

    /// <summary>
    /// Takes away the mob's path. It goes back to whatever it would normally do.
    /// </summary>
    public bool ClearPath(EntityUid mob)
    {
        if (!HasComp<NPCRouteFollowerComponent>(mob))
            return false;

        RemComp<NPCRouteFollowerComponent>(mob);

        if (TryComp<HTNComponent>(mob, out var htn))
            Interrupt(htn);

        return true;
    }

    /// <summary>
    /// True while this mob still has somewhere to walk and wants to stay awake for it.
    /// The proximity sleep system asks this before putting a mob to sleep.
    /// </summary>
    public bool WantsAwake(EntityUid mob)
    {
        return TryComp<NPCRouteFollowerComponent>(mob, out var follower)
               && follower.KeepAwake
               && (follower.AttackTarget != null ||
                   follower.FollowTarget != null ||
                   !follower.Finished && follower.Waypoints.Count > 0);
    }

    #endregion

    private void OnFollowerShutdown(Entity<NPCRouteFollowerComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<HTNComponent>(ent, out var htn))
            ClearKeys(htn);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckDelay;

        var query = EntityQueryEnumerator<NPCRouteFollowerComponent, HTNComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var follower, out var htn, out var xform))
        {
            UpdateFollower(uid, follower, htn, xform);
        }

        // Targets change as mobs fight and follow, so keep what each admin gets sent up to date
        foreach (var session in new List<ICommonSession>(_picked.Keys))
        {
            RefreshSent(session);
        }
    }

    /// <summary>
    /// Makes sure the admin keeps getting sent their picked mobs and whatever those mobs are going after,
    /// however far away they are, and stops sending anything they no longer need.
    /// </summary>
    private void RefreshSent(ICommonSession session)
    {
        var want = new HashSet<EntityUid>();

        if (session.Status != SessionStatus.Disconnected &&
            CanOrder(session) &&
            _picked.TryGetValue(session, out var picked))
        {
            picked.RemoveWhere(mob => !Exists(mob) || TerminatingOrDeleted(mob));

            foreach (var mob in picked)
            {
                want.Add(mob);

                if (!TryComp<NPCRouteFollowerComponent>(mob, out var follower))
                    continue;

                if (follower.AttackTarget is { } target && CanSend(target))
                    want.Add(target);

                if (follower.FollowTarget is { } lead && CanSend(lead))
                    want.Add(lead);
            }
        }

        var sent = _sent.GetOrNew(session);

        foreach (var uid in sent)
        {
            if (!want.Contains(uid) && Exists(uid))
                _pvs.RemoveSessionOverride(uid, session);
        }

        foreach (var uid in want)
        {
            if (!sent.Contains(uid))
                _pvs.AddSessionOverride(uid, session);
        }

        if (want.Count == 0)
        {
            _sent.Remove(session);
            _picked.Remove(session);
            return;
        }

        _sent[session] = want;
    }

    // Never send a whole grid or map this way, only normal things
    private bool CanSend(EntityUid uid)
    {
        return Exists(uid) && !TerminatingOrDeleted(uid) && !HasComp<MapGridComponent>(uid) && !HasComp<MapComponent>(uid);
    }

    private void UpdateFollower(EntityUid uid,
        NPCRouteFollowerComponent follower,
        HTNComponent htn,
        TransformComponent xform)
    {
        if (xform.MapID == MapId.Nullspace)
            return;

        // Dead mobs don't walk, and a player controlling the mob is in charge of it
        if (TryComp<MobStateComponent>(uid, out var state) && state.CurrentState == MobState.Dead)
            return;

        if (HasComp<ActorComponent>(uid))
            return;

        // Drop any spots that stopped making sense, like ones on a grid that got deleted or on another map
        for (var i = follower.Waypoints.Count - 1; i >= 0; i--)
        {
            var spot = follower.Waypoints[i];
            if (spot.IsValid(EntityManager) && _transform.GetMapId(spot) == xform.MapID)
                continue;

            follower.Waypoints.RemoveAt(i);
            if (i < follower.Index)
                follower.Index--;
        }

        UpdateAttack(uid, follower, htn, xform);
        UpdateFollow(follower, htn, xform);

        if (follower.Waypoints.Count == 0)
        {
            if (follower.AttackTarget == null && follower.FollowTarget == null)
            {
                RemCompDeferred<NPCRouteFollowerComponent>(uid);
                return;
            }

            // Following uses the normal march step, just pointed at the thing being followed so it moves with it
            if (follower.FollowTarget is { } lead)
            {
                htn.Blackboard.SetValue(TargetKey, new EntityCoordinates(lead, System.Numerics.Vector2.Zero));
                htn.Blackboard.SetValue(RangeKey, follower.FollowRange);
            }
            else
            {
                // Only attacking, no walk to do
                htn.Blackboard.Remove<EntityCoordinates>(TargetKey);
            }

            WakeIfNeeded(uid, htn, state);
            return;
        }

        follower.Index = Math.Clamp(follower.Index, 0, follower.Waypoints.Count - 1);

        // Reached the spot, so move on to the next one, or hold if it was the last
        if (!follower.Finished &&
            _transform.InRange(xform.Coordinates, follower.Waypoints[follower.Index], follower.ArriveRange + ArriveSlack))
        {
            if (follower.Index + 1 < follower.Waypoints.Count)
                follower.Index++;
            else
                follower.Finished = true;
        }

        htn.Blackboard.SetValue(TargetKey, follower.Waypoints[follower.Index]);
        htn.Blackboard.SetValue(RangeKey, follower.ArriveRange);

        WakeIfNeeded(uid, htn, state);
    }

    /// <summary>
    /// Keeps the attack slots filled while the target is still worth hitting, and clears them once it isn't.
    /// The fight steps wipe the slot when they end, so filling it again here is what keeps the mob on it.
    /// </summary>
    private void UpdateAttack(EntityUid uid, NPCRouteFollowerComponent follower, HTNComponent htn, TransformComponent xform)
    {
        if (follower.AttackTarget is not { } target)
            return;

        if (!CanAttack(target) ||
            Transform(target).MapID != xform.MapID ||
            _powerArmor.TryGetTargetState(target, out var targetState) && targetState != MobState.Alive)
        {
            follower.AttackTarget = null;
            htn.Blackboard.Remove<EntityUid>(AttackKey);
            htn.Blackboard.Remove<EntityCoordinates>(AttackCoordsKey);
            return;
        }

        htn.Blackboard.SetValue(AttackKey, target);
        htn.Blackboard.SetValue(AttackCoordsKey, new EntityCoordinates(target, System.Numerics.Vector2.Zero));
    }

    /// <summary>
    /// Stops following once the thing being followed is gone or ended up on another map.
    /// </summary>
    private void UpdateFollow(NPCRouteFollowerComponent follower, HTNComponent htn, TransformComponent xform)
    {
        if (follower.FollowTarget is not { } lead)
            return;

        if (CanFollow(lead) && Transform(lead).MapID == xform.MapID)
            return;

        follower.FollowTarget = null;
        htn.Blackboard.Remove<EntityCoordinates>(TargetKey);
    }

    /// <summary>
    /// Anything that's really in the world can be followed, a mob, a player, the admin's own ghost or an item.
    /// Grids and maps can't since they don't walk anywhere.
    /// </summary>
    private bool CanFollow(EntityUid target)
    {
        return CanSend(target) && Transform(target).MapID != MapId.Nullspace;
    }

    /// <summary>
    /// Only things that can take damage are worth attacking.
    /// </summary>
    private bool CanAttack(EntityUid target)
    {
        return Exists(target) && !TerminatingOrDeleted(target) && HasComp<DamageableComponent>(target);
    }

    // Make sure a mob with orders is awake so it actually moves
    private void WakeIfNeeded(EntityUid uid, HTNComponent htn, MobStateComponent? state)
    {
        if (WantsAwake(uid) &&
            !_npc.IsAwake(uid, htn) && // #Cythisiax Fixed - Wizden IsAwake takes the HTNComponent
            (state == null || state.CurrentState == MobState.Alive))
        {
            _npc.WakeNPC(uid, htn);
        }
    }

    /// <summary>
    /// Drops whatever the mob is doing so it plans again right away with its new orders.
    /// </summary>
    private void Interrupt(HTNComponent htn)
    {
        if (htn.Plan != null)
        {
            _htn.ShutdownTask(htn.Plan.CurrentOperator, htn.Blackboard, HTNOperatorStatus.Failed);
            _htn.ShutdownPlan(htn);
            htn.Plan = null;
        }

        _htn.Replan(htn);
    }

    private static void ClearKeys(HTNComponent htn)
    {
        htn.Blackboard.Remove<EntityCoordinates>(TargetKey);
        htn.Blackboard.Remove<float>(RangeKey);
        htn.Blackboard.Remove<EntityUid>(AttackKey);
        htn.Blackboard.Remove<EntityCoordinates>(AttackCoordsKey);
    }
}
