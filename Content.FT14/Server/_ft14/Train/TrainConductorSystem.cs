// #Cythisiax Added - conductor jobs only open while the train is loaded, and a new conductor starts in the cab
using Content.Server.GameTicking;
using Content.Shared.Station.Components; // #Cythisiax Edited - StationJobsComponent is Shared in Wizden
using Content.Server.Station.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Roles;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Train;

/// <summary>
/// No train means nothing to conduct, so the conductor slots stay shut until an admin loads the train.
/// Once it's in, the slots open, and anyone joining as conductor shows up in the cab next to the console.
/// If the train gets deleted the slots shut again. Conductors already playing stay.
/// </summary>
public sealed partial class TrainConductorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TrainSystem _train = default!;
    [Dependency] private ServerStationJobsSystem _jobs = default!; // #Cythisiax Edited - Wizden keeps TrySetJobSlot on the server subclass
    [Dependency] private SharedTransformSystem _xform = default!;

    private static readonly ProtoId<JobPrototype> ConductorJob = "N14TrainConductor";
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(2);

    // whether each station's conductor slots are open right now
    private readonly Dictionary<EntityUid, bool> _open = new();
    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawned);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _open.Clear());
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;
        _nextCheck = _timing.CurTime + CheckEvery;

        var trainIn = _train.AnyTrain() != null;
        var query = EntityQueryEnumerator<StationJobsComponent>();
        while (query.MoveNext(out var station, out var jobs))
        {
            // only stations that have the conductor job at all
            var setupJobs = jobs.SetupAvailableJobs; // RA0002: read into a local, then call
            if (!setupJobs.TryGetValue(ConductorJob, out var setup)) // #Cythisiax Edited - Wizden stores int[2]
                continue;

            // only touch the slots when the train comes or goes, so taken slots don't refill
            if (_open.TryGetValue(station, out var open) && open == trainIn)
                continue;

            var slots = trainIn ? SlotsWhenOpen(setup) : 0;
            _jobs.TrySetJobSlot(station, ConductorJob.Id, slots, createSlot: true, jobs);
            _open[station] = trainIn;
        }
    }

    /// <summary>
    /// How many conductors the map asks for once the train is in, its mid round number.
    /// </summary>
    private static int SlotsWhenOpen(int[] setup)
    {
        if (setup.Length > 1 && setup[1] >= 0) // #Cythisiax Edited - negative means unlimited, fall through
            return setup[1];
        if (setup.Length > 0 && setup[0] >= 0)
            return setup[0];
        return 2;
    }

    private void OnPlayerSpawned(PlayerSpawnCompleteEvent ev)
    {
        // #Cythisiax Fixed - the job can be empty, so compare the plain names
        if (ev.JobId != ConductorJob.Id)
            return;

        if (_train.AnyTrain() is not { } train)
            return; // no train somehow, they just keep their normal spawn

        // stand them on the tile just south of the cab console, which is where the chair is
        var consoles = EntityQueryEnumerator<TrainConsoleComponent, TransformComponent>();
        while (consoles.MoveNext(out _, out _, out var xform))
        {
            if (xform.GridUid != train.Owner)
                continue;

            var spot = new EntityCoordinates(train.Owner, xform.LocalPosition + new System.Numerics.Vector2(0f, -1f));
            _xform.SetCoordinates(ev.Mob, spot);
            return;
        }
    }
}
