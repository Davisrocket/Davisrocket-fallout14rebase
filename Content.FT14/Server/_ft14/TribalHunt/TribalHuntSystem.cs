using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Content.Server.Actions;
using Content.Shared._ft14.TribalHunt;
using Content.Shared._ft14.Warcry;
using Content.Shared.GameTicking;
using Content.Shared.Mobs.Systems;
using Content.Shared.Mind;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.TribalHunt;

/// <summary>
/// Tribal hunt flow. Anyone in the tribe can call a hunt and the war party size picks the prey.
/// Elders can call the legendary beast straight away.
/// </summary>
// #Cythisiax Changed - hunt rework, the prey, rest times and rewards now come from the hunt pools
public sealed partial class TribalHuntSystem : EntitySystem
{
    private enum TribalHuntStage : byte
    {
        Inactive,
        Gathering,
        Active,
    }

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private LegendaryCreatureSpawnerSystem _huntSpawner = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    // A Chief or Elder calling counts as 2 extra hunters
    private const int LeaderHunterWeight = 2;
    private const string TreeDepartment = "Tribe";
    private static readonly TimeSpan GatheringTime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan TickDelay = TimeSpan.FromSeconds(2);

    private TribalHuntStage _stage = TribalHuntStage.Inactive;
    private TimeSpan _gatheringEndsAt;
    private TimeSpan _huntEndsAt;
    private TimeSpan _nextHuntAt;
    private TimeSpan _nextTick;
    private EntityUid? _huntCaller;
    private string _targetDepartment = TreeDepartment;
    private bool _forceLegendary;
    private bool _calledByLeader;
    private HuntPoolPrototype? _pool;
    private string _preyName = string.Empty;
    private int _requiredTargets;
    private int _defeatedTargets;
    private readonly HashSet<EntityUid> _activeHuntTargets = new();
    private readonly HashSet<EntityUid> _joinedHunters = new();
    private readonly HashSet<EntityUid> _participants = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);

        SubscribeLocalEvent<TribalHuntLeaderComponent, ComponentStartup>(OnLeaderStartup);
        SubscribeLocalEvent<TribalHuntLeaderComponent, MapInitEvent>(OnLeaderMapInit); // #Cythisiax Fixed - actions on MapInit (engine 299 logs an error otherwise)
        SubscribeLocalEvent<TribalHuntLeaderComponent, ComponentShutdown>(OnLeaderShutdown);
        SubscribeLocalEvent<TribalHuntLeaderComponent, PerformTribalStartHuntActionEvent>(OnStartLegendaryHuntAction);

        SubscribeLocalEvent<TribalHuntParticipantComponent, ComponentStartup>(OnParticipantStartup);
        SubscribeLocalEvent<TribalHuntParticipantComponent, MapInitEvent>(OnParticipantMapInit); // #Cythisiax Fixed - actions on MapInit (engine 299 logs an error otherwise)
        SubscribeLocalEvent<TribalHuntParticipantComponent, ComponentShutdown>(OnParticipantShutdown);
        SubscribeLocalEvent<TribalHuntParticipantComponent, PerformTribalStartMinorHuntActionEvent>(OnStartMinorHuntAction);
        SubscribeLocalEvent<TribalHuntParticipantComponent, PerformTribalToggleHuntGuiActionEvent>(OnToggleHuntGuiAction);

        SubscribeLocalEvent<HuntPreyKilledEvent>(OnPreyKilled);
        SubscribeLocalEvent<HuntPreyComponent, ComponentShutdown>(OnPreyShutdown);
        SubscribeNetworkEvent<TribalHuntJoinRequestEvent>(OnJoinRequest);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_stage == TribalHuntStage.Inactive)
            return;

        var now = _timing.CurTime;

        if (_stage == TribalHuntStage.Gathering && now >= _gatheringEndsAt)
        {
            BeginActiveHunt();
            return;
        }

        if (_stage == TribalHuntStage.Active && (_activeHuntTargets.Count == 0 || now >= _huntEndsAt))
        {
            EndHunt(GetFailureText());
            return;
        }

        if (now < _nextTick)
            return;

        _nextTick = now + TickDelay;

        // dead or gone hunters drop out, and only a real change gets sent
        var pruned = _joinedHunters.RemoveWhere(uid => !Exists(uid) || _mobState.IsDead(uid)) > 0;

        if (_stage == TribalHuntStage.Active)
            BroadcastToHunters(); // keeps the trail text fresh
        else if (pruned)
            BroadcastToTribe();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        ResetHunt();
        _nextHuntAt = TimeSpan.Zero;
    }

    private void ResetHunt()
    {
        _stage = TribalHuntStage.Inactive;
        _huntCaller = null;
        _forceLegendary = false;
        _calledByLeader = false;
        _pool = null;
        _preyName = string.Empty;
        _requiredTargets = 0;
        _defeatedTargets = 0;
        _gatheringEndsAt = TimeSpan.Zero;
        _huntEndsAt = TimeSpan.Zero;
        _nextTick = TimeSpan.Zero;
        _activeHuntTargets.Clear();
        _joinedHunters.Clear();
    }

    private void OnLeaderStartup(EntityUid uid, TribalHuntLeaderComponent component, ComponentStartup args)
    {
        // Added at runtime to an already map-initialized entity, MapInit will not fire again.
        if (MetaData(uid).EntityLifeStage >= EntityLifeStage.MapInitialized)
            _actions.AddAction(uid, ref component.StartActionEntity, component.StartAction);
    }

    private void OnLeaderMapInit(EntityUid uid, TribalHuntLeaderComponent component, MapInitEvent args)
    {
        _actions.AddAction(uid, ref component.StartActionEntity, component.StartAction);
    }

    private void OnLeaderShutdown(EntityUid uid, TribalHuntLeaderComponent component, ComponentShutdown args)
    {
        _actions.RemoveAction(uid, component.StartActionEntity);
    }

    private void OnParticipantStartup(EntityUid uid, TribalHuntParticipantComponent component, ComponentStartup args)
    {
        _participants.Add(uid);

        // Added at runtime to an already map-initialized entity, MapInit will not fire again.
        if (MetaData(uid).EntityLifeStage >= EntityLifeStage.MapInitialized)
            GrantParticipantActions(uid, component);

        if (_stage != TribalHuntStage.Inactive)
            SendState(uid);
    }

    private void OnParticipantMapInit(EntityUid uid, TribalHuntParticipantComponent component, MapInitEvent args)
    {
        GrantParticipantActions(uid, component);
    }

    private void GrantParticipantActions(EntityUid uid, TribalHuntParticipantComponent component)
    {
        _actions.AddAction(uid, ref component.OpenTrackerActionEntity, component.OpenTrackerAction);
        _actions.AddAction(uid, ref component.StartMinorHuntActionEntity, component.StartMinorHuntAction);
    }

    private void OnParticipantShutdown(EntityUid uid, TribalHuntParticipantComponent component, ComponentShutdown args)
    {
        _participants.Remove(uid);
        _actions.RemoveAction(uid, component.OpenTrackerActionEntity);
        _actions.RemoveAction(uid, component.StartMinorHuntActionEntity);
    }

    private void OnToggleHuntGuiAction(EntityUid uid, TribalHuntParticipantComponent component, PerformTribalToggleHuntGuiActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!TryComp<ActorComponent>(uid, out var actor))
            return;

        RaiseNetworkEvent(new TribalHuntToggleWindowEvent(), actor.PlayerSession);
    }

    private void OnStartLegendaryHuntAction(EntityUid uid, TribalHuntLeaderComponent component, PerformTribalStartHuntActionEvent args)
    {
        if (args.Handled)
            return;

        // #Cythisiax Fixed - the button only goes on cooldown when a hunt really starts. Pressing it while the
        // tribe was resting used to lock your button for 5 minutes and it looked like hunts were broken
        args.Handled = TryStartHunt(uid, component.TargetDepartment, legendary: true);
    }

    private void OnStartMinorHuntAction(EntityUid uid, TribalHuntParticipantComponent component, PerformTribalStartMinorHuntActionEvent args)
    {
        if (args.Handled)
            return;

        // #Cythisiax Fixed - same here, no cooldown when the hunt did not start
        args.Handled = TryStartHunt(uid, component.TargetDepartment, legendary: false);
    }

    /// <summary>
    /// One way in for both hunt calls. A legendary call needs a Chief or Elder.
    /// </summary>
    private bool TryStartHunt(EntityUid caller, string department, bool legendary)
    {
        var isLeader = TryComp<TribalHuntLeaderComponent>(caller, out var leader) && CanLeadHunt(caller, leader);

        if (legendary ? !isLeader : !IsInDepartment(caller, department))
        {
            Notify(caller, Loc.GetString(legendary
                ? "tribal-hunt-popup-cannot-lead"
                : "tribal-hunt-popup-cannot-start-minor"));
            return false;
        }

        if (_stage != TribalHuntStage.Inactive)
        {
            Notify(caller, Loc.GetString("tribal-hunt-popup-already-active"));
            return false;
        }

        // hunts rest between calls
        if (!HuntRested(caller))
            return false;

        StartGathering(caller, department, legendary, isLeader);
        return true;
    }

    private void StartGathering(EntityUid caller, string department, bool forceLegendary, bool calledByLeader)
    {
        ResetHunt();

        _stage = TribalHuntStage.Gathering;
        _targetDepartment = department;
        _huntCaller = caller;
        _forceLegendary = forceLegendary;
        _calledByLeader = calledByLeader;
        _gatheringEndsAt = _timing.CurTime + GatheringTime;

        // the tree calls hunts too but it is never a hunter
        if (HasComp<TribalHuntParticipantComponent>(caller))
            _joinedHunters.Add(caller);

        BroadcastToTribe();
    }

    private void OnJoinRequest(TribalHuntJoinRequestEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } uid)
            return;

        if (_mobState.IsDead(uid))
            return;

        if (_stage != TribalHuntStage.Gathering)
        {
            Notify(uid, Loc.GetString("tribal-hunt-popup-join-closed"));
            return;
        }

        if (!HasComp<TribalHuntParticipantComponent>(uid) || !IsInDepartment(uid, _targetDepartment))
        {
            Notify(uid, Loc.GetString("tribal-hunt-popup-not-tribe"));
            return;
        }

        if (!_joinedHunters.Add(uid))
        {
            Notify(uid, Loc.GetString("tribal-hunt-popup-already-joined"));
            return;
        }

        BroadcastToTribe();
    }

    private void BeginActiveHunt()
    {
        if (_huntCaller is not { } caller || !Exists(caller) || _mobState.IsDead(caller))
        {
            EndHunt(GetFailureText());
            return;
        }

        var xform = Transform(caller);
        if (xform.MapID == MapId.Nullspace)
        {
            EndHunt(GetFailureText());
            return;
        }

        var weight = GetPartyWeight();
        if (_forceLegendary)
            weight = Math.Max(weight, _huntSpawner.LegendaryWeight);

        if (!_huntSpawner.TrySpawnHunt(_transform.GetMapCoordinates(caller, xform), weight, out var result))
        {
            EndHunt(GetFailureText());
            return;
        }

        _activeHuntTargets.Clear();
        foreach (var target in result.Targets)
        {
            if (Exists(target))
                _activeHuntTargets.Add(target);
        }

        if (_activeHuntTargets.Count == 0)
        {
            EndHunt(GetFailureText());
            return;
        }

        _pool = result.Pool;
        _preyName = Loc.GetString(result.PreyName);
        _requiredTargets = _activeHuntTargets.Count;
        _defeatedTargets = 0;
        _stage = TribalHuntStage.Active;
        _huntEndsAt = _timing.CurTime + _pool.Duration;
        _nextTick = _timing.CurTime + TickDelay;

        // everyone in the tribe hears the join window is closed
        BroadcastToTribe();
    }

    private void CompleteHunt()
    {
        if (_pool is not { } pool)
        {
            EndHunt(GetFailureText());
            return;
        }

        var hunters = new List<EntityUid>();
        foreach (var uid in _joinedHunters)
        {
            if (Exists(uid) && !_mobState.IsDead(uid))
                hunters.Add(uid);
        }

        var expiresAt = _timing.CurTime + pool.RewardDuration;
        foreach (var uid in hunters)
        {
            if (!HasComp<MovementSpeedModifierComponent>(uid) || !IsInDepartment(uid, _targetDepartment))
                continue;

            var buff = EnsureComp<WarcryBuffComponent>(uid);
            buff.SpeedBonus = Math.Max(buff.SpeedBonus, pool.RewardSpeedBonus);
            if (expiresAt > buff.ExpiresAt)
                buff.ExpiresAt = expiresAt;

            Dirty(uid, buff);
            _movementSpeed.RefreshMovementSpeedModifiers(uid);
        }

        RaiseLocalEvent(new TribalHuntCompletedEvent(pool.Legendary, hunters));

        EndHunt(Loc.GetString("tribal-hunt-popup-complete", ("seconds", CeilSeconds(pool.RewardDuration))),
            cleanupTargets: false);
    }

    private void EndHunt(string statusText, bool cleanupTargets = true)
    {
        // #Cythisiax Fixed - a minor call that grew into a deathclaw because lots of people joined used to get
        // double the legendary rest, 30 whole minutes. Now it is the normal 15 minute legendary rest, and a
        // hunt that never got its prey out only rests like a minor one
        var restPool = _pool ?? GetPreviewPool();
        var rest = restPool?.Rest ?? TimeSpan.Zero;
        if (_pool == null && restPool is { Legendary: true })
            rest = TimeSpan.FromMinutes(5);
        _nextHuntAt = _timing.CurTime + rest;

        var targets = new List<EntityUid>(_activeHuntTargets);
        var hunters = new List<EntityUid>(_joinedHunters);

        ResetHunt();

        // dead prey stay as corpses, living prey leave with the hunt
        if (cleanupTargets)
        {
            foreach (var target in targets)
            {
                if (Exists(target) && !_mobState.IsDead(target))
                    QueueDel(target);
            }
        }

        foreach (var uid in hunters)
        {
            if (Exists(uid) && !_mobState.IsDead(uid))
                Notify(uid, statusText);
        }

        BroadcastToTribe(statusText);
    }

    private void OnPreyKilled(HuntPreyKilledEvent args)
    {
        // the kill leaves the target set first so the shutdown handler does not fail the hunt
        if (_stage != TribalHuntStage.Active || !_activeHuntTargets.Remove(args.Prey))
            return;

        if (TryComp<HuntPreyComponent>(args.Prey, out var prey))
        {
            var coords = Transform(args.Prey).Coordinates;
            for (var i = 0; i < prey.TrophyCount; i++)
            {
                Spawn(prey.Trophy, coords);
            }
        }

        _defeatedTargets = Math.Min(_requiredTargets, _defeatedTargets + 1);

        if (_activeHuntTargets.Count == 0)
        {
            CompleteHunt();
            return;
        }

        BroadcastToHunters();
    }

    private void OnPreyShutdown(EntityUid uid, HuntPreyComponent component, ComponentShutdown args)
    {
        if (_stage != TribalHuntStage.Active || !_activeHuntTargets.Remove(uid))
            return;

        EndHunt(GetFailureText());
    }

    private string GetFailureText()
    {
        return Loc.GetString("tribal-hunt-popup-failed");
    }

    private string BuildStatusText()
    {
        return _stage switch
        {
            TribalHuntStage.Gathering => Loc.GetString("tribal-hunt-gui-status-gathering"),
            TribalHuntStage.Active => Loc.GetString("tribal-hunt-gui-status-active", ("prey", _preyName)),
            _ => Loc.GetString("tribal-hunt-gui-status-idle"),
        };
    }

    private int GetPartyWeight()
    {
        return _joinedHunters.Count + (_calledByLeader ? LeaderHunterWeight : 0);
    }

    /// <summary>
    /// The pool this party would draw from right now.
    /// </summary>
    private HuntPoolPrototype? GetPreviewPool()
    {
        var weight = GetPartyWeight();
        if (_forceLegendary)
            weight = Math.Max(weight, _huntSpawner.LegendaryWeight);

        return _huntSpawner.GetPoolFor(weight);
    }

    // Same job lookup for the leader check and the tribe check
    private bool TryGetJob(EntityUid uid, [NotNullWhen(true)] out JobPrototype? job)
    {
        job = null;

        if (!_mind.TryGetMind(uid, out var mindId, out _))
            return false;

        return _jobs.MindTryGetJob(mindId, out job);
    }

    private bool CanLeadHunt(EntityUid uid, TribalHuntLeaderComponent component)
    {
        if (!IsInDepartment(uid, component.TargetDepartment))
            return false;

        if (component.ActivatorJobs == null || component.ActivatorJobs.Count == 0)
            return true;

        return TryGetJob(uid, out var job) && component.ActivatorJobs.Contains(job.ID);
    }

    // #Misfits Fix - resolved against the target department's role list so dual-citizenship tribe jobs
    // (SuperMutantTribal, SyntheticProtectronTribal) count as tribe members for hunts.
    private bool IsInDepartment(EntityUid uid, string departmentId)
    {
        return TryGetJob(uid, out var job)
               && _prototypes.TryIndex<DepartmentPrototype>(departmentId, out var department)
               && department.Roles.Contains(job.ID);
    }

    private static int CeilSeconds(TimeSpan time)
    {
        return Math.Max(0, (int) Math.Ceiling(time.TotalSeconds));
    }

    private void Notify(EntityUid uid, string text)
    {
        _popup.PopupEntity(text, uid, uid);
    }

    // hunts rest a while after each one ends
    private bool HuntRested(EntityUid caller)
    {
        if (_timing.CurTime >= _nextHuntAt)
            return true;

        Notify(caller, Loc.GetString("tribal-hunt-popup-resting",
            ("seconds", CeilSeconds(_nextHuntAt - _timing.CurTime))));
        return false;
    }

    // the Tree of Life spirit calls a legendary hunt from the tree, ignoring the rest timer
    public bool TryCallHuntFromTree(EntityUid tree)
    {
        if (_stage != TribalHuntStage.Inactive)
            return false;

        StartGathering(tree, TreeDepartment, forceLegendary: true, calledByLeader: true);
        return true;
    }

    /// <summary>
    /// Sends the state to everyone in the tribe. Used when the stage or the join count really changes.
    /// </summary>
    private void BroadcastToTribe(string? statusText = null)
    {
        foreach (var uid in _participants)
        {
            if (IsInDepartment(uid, _targetDepartment))
                SendState(uid, statusText);
        }
    }

    private void BroadcastToHunters()
    {
        foreach (var uid in _joinedHunters)
        {
            SendState(uid);
        }
    }

    private void SendState(EntityUid uid, string? statusText = null)
    {
        if (!TryComp<ActorComponent>(uid, out var actor) || _mobState.IsDead(uid))
            return;

        var gathering = _stage == TribalHuntStage.Gathering;
        var active = _stage == TribalHuntStage.Active;
        var isJoined = _joinedHunters.Contains(uid);

        // while gathering, show what this party would earn right now
        var pool = active ? _pool : gathering ? GetPreviewPool() : null;

        var state = new TribalHuntUiState
        {
            Active = active,
            Offered = _defeatedTargets,
            Required = _requiredTargets,
            EndsAt = gathering ? _gatheringEndsAt : active ? _huntEndsAt : TimeSpan.Zero,
            StatusText = statusText ?? BuildStatusText(),
            CoordinatesKnown = active,
            CoordinatesText = active ? TrailText(uid) : string.Empty,
            JoinWindowOpen = gathering,
            CanJoin = gathering && !isJoined && IsInDepartment(uid, _targetDepartment),
            IsJoined = isJoined,
            JoinedHunters = _joinedHunters.Count,
            PreyName = active ? _preyName : string.Empty,
            RewardPercent = pool == null ? 0 : (int) Math.Round(pool.RewardSpeedBonus * 100f),
            RewardSeconds = pool == null ? 0 : CeilSeconds(pool.RewardDuration),
            PartyWeight = GetPartyWeight(),
            BeastWeight = gathering && !_forceLegendary ? _huntSpawner.LegendaryWeight : 0,
        };

        RaiseNetworkEvent(new TribalHuntUiUpdateEvent { State = state }, actor.PlayerSession);
    }

    private EntityUid? GetTrackedTarget()
    {
        foreach (var uid in _activeHuntTargets)
        {
            if (Exists(uid))
                return uid;
        }

        return null;
    }

    // track prey by direction like a real hunter. Says which way and how far
    private string TrailText(EntityUid viewer)
    {
        if (GetTrackedTarget() is not { } target)
            return Loc.GetString("tribal-hunt-gui-coordinate-pending");

        var from = _transform.GetMapCoordinates(viewer);
        var to = _transform.GetMapCoordinates(target);
        if (from.MapId != to.MapId)
            return Loc.GetString("tribal-hunt-trail-lost");

        var delta = to.Position - from.Position;
        var distance = delta.Length();
        if (distance < 10f)
            return Loc.GetString("tribal-hunt-trail-close");

        // +Y is north, bearings go clockwise from north
        var bearing = (90.0 - Math.Atan2(delta.Y, delta.X) * 180.0 / Math.PI + 360.0) % 360.0;
        var sector = (int) Math.Round(bearing / 45.0) % 8;
        var direction = Loc.GetString($"tribal-hunt-dir-{sector}");
        var paces = (int) (Math.Round(distance / 10f) * 10);
        return Loc.GetString("tribal-hunt-trail", ("direction", direction), ("paces", paces));
    }
}
