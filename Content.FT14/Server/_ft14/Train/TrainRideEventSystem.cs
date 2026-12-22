// #Cythisiax Added - Random trouble out on the train ride. Raider roadblocks, ghouls, engine breakdowns and dust storms.
using System.Numerics;
using Content.Server.Popups;
using Content.Shared._ft14.Train;
using Content.Shared.Interaction;
using Content.Shared.Examine;
using Content.Shared.Mind.Components;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Train;

/// <summary>
/// Each time the train pulls onto the train ride it gets one roll for something to go wrong.
/// Raiders can block the line with a barricade, which riders have to smash to get going again.
/// Feral ghouls can wander onto the track and swarm the stopped train for a bit.
/// The engine can give out, and someone has to wrench the engine hatch in the conductor cab.
/// A dust storm can roll in and slow the train to a crawl until it passes.
/// A roadblock or broken engine sorts itself out after a while if nobody deals with it, so the train never sits forever.
/// Nothing here runs on the round end trip, that one never takes the ride.
/// </summary>
public sealed partial class TrainRideEventSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private TrainSystem _train = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private PopupSystem _popup = default!;

    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(0.5);
    private static readonly SoundSpecifier SparkSound = new SoundCollectionSpecifier("sparks");
    private static readonly ProtoId<ToolQualityPrototype> WrenchQuality = "Anchoring"; // #Cythisiax Edited - RA0033, typed proto id

    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TrainEnginePanelComponent, InteractUsingEvent>(OnPanelUsed);
        SubscribeLocalEvent<TrainEnginePanelComponent, TrainEngineRepairDoAfterEvent>(OnPanelRepaired);
        SubscribeLocalEvent<TrainEnginePanelComponent, ExaminedEvent>(OnPanelExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckEvery;

        var query = EntityQueryEnumerator<TrainComponent, TrainRideEventsComponent>();
        while (query.MoveNext(out var uid, out var train, out var events))
        {
            Tick((uid, train), events, now);
        }
    }

    private void Tick(Entity<TrainComponent> train, TrainRideEventsComponent events, TimeSpan now)
    {
        // Off the ride, or on the round end trip. Wrap up anything that was going on.
        if (!_train.IsOnRide(train.Comp) || train.Comp.RoundEndTrip || train.Comp.Launching || train.Comp.Finished)
        {
            if (events.Active != TrainRideEventKind.None || events.Spawned.Count > 0)
                CleanUp(train, events);

            events.Pending = TrainRideEventKind.None;
            return;
        }

        // #Cythisiax Added - trouble's over, waiting for everyone to climb back on
        if (events.Boarding)
        {
            TickBoarding(train, events, now);
            return;
        }

        // Fresh ride, one roll.
        if (events.RolledRide != train.Comp.RideCount)
        {
            events.RolledRide = train.Comp.RideCount;
            events.Pending = TrainRideEventKind.None;
            if (_random.Prob(events.Chance))
            {
                events.Pending = _random.Pick(new[]
                {
                    TrainRideEventKind.RaiderRoadblock,
                    TrainRideEventKind.Ghouls,
                    TrainRideEventKind.EngineTrouble,
                    TrainRideEventKind.DustStorm,
                });

                var spread = (events.MaxDelay - events.MinDelay).TotalSeconds;
                events.PendingAt = now + events.MinDelay + TimeSpan.FromSeconds(_random.NextDouble() * Math.Max(spread, 0));
            }
        }

        if (events.Active == TrainRideEventKind.None)
        {
            if (events.Pending != TrainRideEventKind.None && now >= events.PendingAt)
            {
                var kind = events.Pending;
                events.Pending = TrainRideEventKind.None;
                Begin(train, events, kind, now);
            }

            return;
        }

        switch (events.Active)
        {
            case TrainRideEventKind.RaiderRoadblock:
                TickRoadblock(train, events, now);
                break;
            case TrainRideEventKind.Ghouls:
                TickGhouls(train, events, now);
                break;
            case TrainRideEventKind.EngineTrouble:
                if (!events.Arrived && train.Comp.CurrentSpeed <= 0f)
                {
                    events.Arrived = true;
                    events.ActiveEnds = now + events.GiveUpAfter;
                }
                else if (events.Arrived && now >= events.ActiveEnds)
                {
                    _train.AnnounceToTrainMap(train, Loc.GetString("train-event-engine-self-fixed"));
                    FixEngine(train, events);
                }
                break;
            case TrainRideEventKind.DustStorm:
                if (now >= events.ActiveEnds)
                {
                    train.Comp.RideSpeedCap = null;
                    events.Active = TrainRideEventKind.None;
                    _train.AnnounceToTrainMap(train, Loc.GetString("train-event-dust-over"));
                }
                break;
        }
    }

    private void Begin(Entity<TrainComponent> train, TrainRideEventsComponent events, TrainRideEventKind kind, TimeSpan now)
    {
        events.Active = kind;
        events.Arrived = false;
        events.Blockers.Clear();

        switch (kind)
        {
            case TrainRideEventKind.RaiderRoadblock:
                train.Comp.RideHalted = true;
                events.ActiveEnds = now + events.GiveUpAfter;
                _train.AnnounceToTrainMap(train, Loc.GetString("train-event-roadblock"), true);
                break;
            case TrainRideEventKind.Ghouls:
                train.Comp.RideHalted = true;
                events.ActiveEnds = now + events.GhoulTime;
                _train.AnnounceToTrainMap(train, Loc.GetString("train-event-ghouls"), true);
                break;
            case TrainRideEventKind.EngineTrouble:
                train.Comp.RideHalted = true;
                events.ActiveEnds = now + events.GiveUpAfter;
                SetEngineBroken(train, true);
                _train.AnnounceToTrainMap(train, Loc.GetString("train-event-engine"));
                break;
            case TrainRideEventKind.DustStorm:
                train.Comp.RideSpeedCap = events.DustStormSpeed;
                events.ActiveEnds = now + events.DustStormTime;
                _train.AnnounceToTrainMap(train, Loc.GetString("train-event-dust"));
                break;
        }

        Log.Info($"Train {ToPrettyString(train.Owner)} ran into {kind} on the train ride");
    }

    #region Roadblock

    private void TickRoadblock(Entity<TrainComponent> train, TrainRideEventsComponent events, TimeSpan now)
    {
        // Wait for the train to come to a stop, then the barricade and raiders show up just ahead.
        if (!events.Arrived)
        {
            if (train.Comp.CurrentSpeed > 0f)
                return;

            events.Arrived = true;
            events.ActiveEnds = now + events.GiveUpAfter; // the clock starts once it's actually stopped
            if (Front(train) is not { } front || front.Rows.Count == 0)
            {
                // Nowhere sensible to put a barricade, so just let it go. Nobody got off, so no boarding call.
                events.Active = TrainRideEventKind.None; // #Cythisiax Edited
                events.Arrived = false;
                train.Comp.RideHalted = false;
                return;
            }

            var barricadeX = MathF.Floor(front.NoseX + front.Dir * 2.5f) + 0.5f; // on a tile, not between two
            foreach (var row in front.Rows)
            {
                var piece = Spawn(events.Barricade, new MapCoordinates(new Vector2(barricadeX, MathF.Floor(row) + 0.5f), front.Map));
                events.Blockers.Add(piece);
                events.Spawned.Add(piece);
            }

            var raiders = _random.Next(3, 6);
            for (var i = 0; i < raiders; i++)
            {
                var x = front.NoseX + front.Dir * _random.NextFloat(5f, 10f);
                var y = _random.Prob(0.5f) ? front.Top + _random.NextFloat(1.5f, 4f) : front.Bottom - _random.NextFloat(1.5f, 4f);
                events.Spawned.Add(Spawn(_random.Pick(events.Raiders), new MapCoordinates(new Vector2(x, y), front.Map)));
            }

            return;
        }

        events.Blockers.RemoveAll(b => TerminatingOrDeleted(b));
        if (events.Blockers.Count == 0)
        {
            _train.AnnounceToTrainMap(train, Loc.GetString("train-event-roadblock-cleared"), true);
            Resume(train, events);
            return;
        }

        if (now < events.ActiveEnds)
            return;

        // Nobody smashed it, so the crew digs the line clear themselves.
        foreach (var piece in events.Blockers)
        {
            QueueDel(piece);
        }

        events.Blockers.Clear();
        _train.AnnounceToTrainMap(train, Loc.GetString("train-event-roadblock-crew"), true);
        Resume(train, events);
    }

    #endregion

    #region Ghouls

    private void TickGhouls(Entity<TrainComponent> train, TrainRideEventsComponent events, TimeSpan now)
    {
        if (!events.Arrived)
        {
            if (train.Comp.CurrentSpeed > 0f)
                return;

            events.Arrived = true;
            events.ActiveEnds = now + events.GhoulTime; // the clock starts once it's actually stopped
            if (Front(train) is not { } front)
                return;

            var ghouls = _random.Next(4, 8);
            for (var i = 0; i < ghouls; i++)
            {
                var x = _random.NextFloat(front.Left - 6f, front.Right + 6f);
                var y = _random.Prob(0.5f) ? front.Top + _random.NextFloat(2f, 6f) : front.Bottom - _random.NextFloat(2f, 6f);
                events.Spawned.Add(Spawn(events.Ghoul, new MapCoordinates(new Vector2(x, y), front.Map)));
            }

            return;
        }

        if (now < events.ActiveEnds)
            return;

        _train.AnnounceToTrainMap(train, Loc.GetString("train-event-ghouls-over"), true);
        Resume(train, events);
    }

    #endregion

    #region Engine

    private void SetEngineBroken(Entity<TrainComponent> train, bool broken)
    {
        var query = EntityQueryEnumerator<TrainEnginePanelComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var panel, out var xform))
        {
            if (xform.GridUid != train.Owner)
                continue;

            panel.Broken = broken;
            if (broken)
                _audio.PlayPvs(SparkSound, uid);
        }
    }

    private void FixEngine(Entity<TrainComponent> train, TrainRideEventsComponent events)
    {
        SetEngineBroken(train, false);
        Resume(train, events);
    }

    private void OnPanelExamined(Entity<TrainEnginePanelComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.Broken ? "train-engine-broken" : "train-engine-fine"));
    }

    private void OnPanelUsed(Entity<TrainEnginePanelComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !ent.Comp.Broken)
            return;

        if (_tool.UseTool(args.Used, args.User, ent, ent.Comp.RepairTime, WrenchQuality, new TrainEngineRepairDoAfterEvent()))
            args.Handled = true;
    }

    private void OnPanelRepaired(Entity<TrainEnginePanelComponent> ent, ref TrainEngineRepairDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !ent.Comp.Broken)
            return;

        args.Handled = true;
        if (_train.TrainUnder(ent) is not { } train || !TryComp<TrainRideEventsComponent>(train, out var events))
        {
            ent.Comp.Broken = false;
            return;
        }

        _popup.PopupEntity(Loc.GetString("train-engine-repaired"), ent, args.User);
        _train.AnnounceToTrainMap(train, Loc.GetString("train-event-engine-fixed"), true);
        FixEngine(train, events);
    }

    #endregion

    /// <summary>
    /// Marks the trouble as over. The train stays stopped and calls everyone back aboard,
    /// and only moves once the boarding time runs out. Anything it spawned stays until the train leaves the ride.
    /// </summary>
    // #Cythisiax Edited - it used to let go straight away, which left people behind and ran down anyone in front
    private void Resume(Entity<TrainComponent> train, TrainRideEventsComponent events)
    {
        events.Active = TrainRideEventKind.None;
        events.Arrived = false;
        events.Blockers.Clear();

        train.Comp.RideHalted = true;
        events.Boarding = true;
        events.BoardingHornDone = false;
        events.BoardingEnds = _timing.CurTime + events.BoardingTime;
        _train.AnnounceToTrainMap(train, Loc.GetString("train-event-boarding",
            ("seconds", (int) events.BoardingTime.TotalSeconds))); // the "all clear" just honked, no second horn
    }

    // #Cythisiax Added - counts down the boarding call, horn near the end, then pulls everyone left outside aboard and goes
    private void TickBoarding(Entity<TrainComponent> train, TrainRideEventsComponent events, TimeSpan now)
    {
        if (!events.BoardingHornDone && now >= events.BoardingEnds - events.BoardingHornBefore)
        {
            events.BoardingHornDone = true;
            _train.AnnounceToTrainMap(train, Loc.GetString("train-event-boarding-last",
                ("seconds", (int) events.BoardingHornBefore.TotalSeconds)), true);
        }

        if (now < events.BoardingEnds)
            return;

        // Nobody gets left out here, and nobody's standing in front of it when it goes.
        _train.BringStragglersAboard(train);
        events.Boarding = false;
        train.Comp.RideHalted = false;
    }

    /// <summary>
    /// The train left the ride. Undo anything still going on and clear away what got spawned out there,
    /// except anything that ended up on board, like a raider's body someone dragged on.
    /// </summary>
    private void CleanUp(Entity<TrainComponent> train, TrainRideEventsComponent events)
    {
        if (events.Active == TrainRideEventKind.EngineTrouble)
            SetEngineBroken(train, false);

        train.Comp.RideHalted = false;
        train.Comp.RideSpeedCap = null;
        events.Boarding = false; // #Cythisiax Added
        events.Active = TrainRideEventKind.None;
        events.Arrived = false;
        events.Blockers.Clear();

        foreach (var uid in events.Spawned)
        {
            // Leave alone anything that ended up on board, or a mob a player has taken over.
            if (TerminatingOrDeleted(uid) || Transform(uid).GridUid == train.Owner
                || TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind)
                continue;

            QueueDel(uid);
        }

        events.Spawned.Clear();
    }

    private record struct FrontInfo(MapId Map, float NoseX, float Dir, float Left, float Right, float Top, float Bottom, List<float> Rows);

    /// <summary>
    /// Where the front of the train is and which way it's heading, for placing things around it.
    /// </summary>
    private FrontInfo? Front(Entity<TrainComponent> train)
    {
        if (!TryComp<MapGridComponent>(train, out var grid) || train.Comp.Target is not { } end || TerminatingOrDeleted(end))
            return null;

        var xform = Transform(train);
        var box = _xform.GetWorldMatrix(xform).TransformBox(grid.LocalAABB);
        var dir = _xform.GetWorldPosition(end).X >= _xform.GetWorldPosition(xform).X ? 1f : -1f;
        var nose = dir > 0 ? box.Right : box.Left;

        // The rows inside the walls, where the track runs.
        var rows = new List<float>();
        for (var y = box.Bottom + 1.5f; y < box.Top - 1f; y += 1f)
        {
            rows.Add(y);
        }

        return new FrontInfo(xform.MapID, nose, dir, box.Left, box.Right, box.Top, box.Bottom, rows);
    }
}
