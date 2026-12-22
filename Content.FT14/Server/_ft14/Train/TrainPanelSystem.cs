// #Cythisiax Added - Server side of the train panel in the admin Staff tab.
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Shared._ft14.Train;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.Interaction; // #Cythisiax Added
using Robust.Shared.Player;

namespace Content.Server._ft14.Train;

/// <summary>
/// Answers the train panel. Tells it where the train is, and sends the train places when an admin presses a button.
/// Only admins get an answer, anyone else is ignored.
/// </summary>
public sealed partial class TrainPanelSystem : EntitySystem
{
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private TrainSystem _train = default!;
    [Dependency] private RandomTownSystem _randomTown = default!; // #Cythisiax Added
    [Dependency] private SharedInteractionSystem _interaction = default!; // #Cythisiax Added - conductor console range
    [Dependency] private TrainFixturesSystem _fixtures = default!; // #Cythisiax Added

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<TrainPanelRequestEvent>(OnRequest);
        SubscribeNetworkEvent<TrainPanelSendEvent>(OnSend);
        SubscribeNetworkEvent<TrainPanelLoadEvent>(OnLoad);
    }

    private bool IsAdmin(ICommonSession session)
    {
        return _admin.HasAdminFlag(session, AdminFlags.Admin);
    }

    private void OnRequest(TrainPanelRequestEvent ev, EntitySessionEventArgs args)
    {
        if (IsAdmin(args.SenderSession) || CanUseConsole(args.SenderSession, ev.Console)) // #Cythisiax Edited
            SendState(args.SenderSession, null);
    }

    // #Cythisiax Added - only a conductor standing at the console may drive the train from it
    /// <summary>
    /// True if this player is right next to a conductor console and allowed to use it.
    /// </summary>
    private bool CanUseConsole(ICommonSession session, NetEntity? console)
    {
        if (console is not { } net || !TryGetEntity(net, out var uid) || session.AttachedEntity is not { } user)
            return false;

        if (!TryComp<TrainConsoleComponent>(uid, out var comp))
            return false;

        return _interaction.InRangeUnobstructed(user, uid.Value) && _fixtures.IsConductor(user, comp.Access, comp.Job);
    }

    private void OnSend(TrainPanelSendEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        // #Cythisiax Edited - a conductor at the train's console can send it too, not just admins
        var byConsole = !IsAdmin(session);
        if (byConsole && !CanUseConsole(session, ev.Console))
            return;

        // #Cythisiax Fixed - ignore made up place numbers
        if (!Enum.IsDefined(ev.Place))
            return;

        var lines = TrainTripCommandHelper.Send(EntityManager, ev.Place);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{session.Name} sent the train to {TrainSystem.PlaceName(ev.Place)} from the {(byConsole ? "conductor console" : "train panel")}");
        SendState(session, string.Join("\n", lines));
    }

    private void OnLoad(TrainPanelLoadEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!IsAdmin(session))
            return;

        var loaded = 0;
        var query = EntityQueryEnumerator<TrainSpawnerComponent, TrainWaypointComponent>();
        while (query.MoveNext(out var uid, out var spawner, out var waypoint))
        {
            if (_train.HasTrain(spawner))
                continue;

            if (_train.SpawnTrain((uid, spawner, waypoint)) != null)
                loaded++;
        }

        if (loaded > 0)
        {
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"{session.Name} loaded the train from the train panel");
        }

        // #Cythisiax Edited - wording comes from the locale file
        SendState(session, Loc.GetString(loaded > 0 ? "train-panel-note-loaded" : "train-panel-note-not-loaded"));
    }

    /// <summary>
    /// Tells one admin's panel where the first train is. The note says how a button press went, if there was one.
    /// </summary>
    private void SendState(ICommonSession session, string? note)
    {
        var query = EntityQueryEnumerator<TrainComponent>();
        if (!query.MoveNext(out _, out var train))
        {
            RaiseNetworkEvent(new TrainPanelStateEvent(false, null, null, Loc.GetString("train-panel-no-train"), note),
                session);
            return;
        }

        var (at, to, status) = _train.Describe(train);
        RaiseNetworkEvent(new TrainPanelStateEvent(true, at, to, status, note,
            _randomTown.TownsLeft()), session); // #Cythisiax Edited - shows how many random towns are left
    }
}
