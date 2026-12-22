// #Cythisiax Added - ported from fork Content.Server/JoinQueue/JoinQueueManager.cs
// The fork released queued players from Discord auth; here the game ticker asks RequestJoin when a session connects.
// Players below the soft cap (or privileged: admin, whitelisted, already in a round) join at once, others wait here.
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.JoinQueue;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using System.Threading.Tasks;
using Prometheus;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._ft14.JoinQueue;

/// <summary>
///     Manages new player connections when the server is full and queues them up, granting access when a slot becomes free.
/// </summary>
public sealed partial class JoinQueueManager
{
    private static readonly Gauge QueueCount = Metrics.CreateGauge(
        "join_queue_count",
        "Amount of players in queue.");

    private static readonly Counter QueueBypassCount = Metrics.CreateCounter(
        "join_queue_bypass_count",
        "Amount of players who bypassed queue by privileges.");

    private static readonly Histogram QueueTimings = Metrics.CreateHistogram(
        "join_queue_timings",
        "Timings of players in queue",
        new HistogramConfiguration()
        {
            LabelNames = new[] { "type" },
            Buckets = Histogram.ExponentialBuckets(1, 2, 14),
        });

    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private IServerNetManager _net = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IEntitySystemManager _entSys = default!;

    /// <summary>
    ///     Queue of waiting player sessions.
    /// </summary>
    private readonly List<ICommonSession> _queue = new(); // A real Queue class can't delete disconnected users

    private bool _isEnabled;

    public int PlayerInQueueCount => _queue.Count;

    /// <summary>
    ///     Players that are actually in the game, without the ones waiting in the queue.
    /// </summary>
    public int ActualPlayersCount => _player.PlayerCount - PlayerInQueueCount;

    public void Initialize()
    {
        _net.RegisterNetMessage<QueueUpdateMessage>();

        _configuration.OnValueChanged(JoinQueueCVars.QueueEnabled, OnQueueCVarChanged, true);
        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    private void OnQueueCVarChanged(bool value)
    {
        _isEnabled = value;

        if (!value)
        {
            foreach (var session in _queue.ToArray())
            {
                session.Channel.Disconnect("Queue was disabled");
            }
        }
    }

    /// <summary>
    ///     Called by the game ticker when a session has connected. Either lets the session into the game or queues it.
    /// </summary>
    public async void RequestJoin(ICommonSession session)
    {
        if (!_isEnabled)
        {
            SendToGame(session);
            return;
        }

        var softMaxPlayers = _configuration.GetCVar(CCVars.SoftMaxPlayers);
        var isPrivileged = await HasPrivilegedJoin(session.UserId);
        var currentOnline = _player.PlayerCount - 1 - PlayerInQueueCount; // Do not count the session being decided
        var haveFreeSlot = currentOnline < softMaxPlayers;
        if (isPrivileged || haveFreeSlot)
        {
            SendToGame(session);

            if (isPrivileged && !haveFreeSlot)
                QueueBypassCount.Inc();

            return;
        }

        if (session.Status == SessionStatus.Disconnected)
            return;

        _queue.Add(session);
        ProcessQueue(false, session.ConnectedTime);
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus != SessionStatus.Disconnected)
            return;

        var wasInQueue = _queue.Remove(e.Session);

        if (!wasInQueue && e.OldStatus != SessionStatus.InGame) // Process queue only if player disconnected from InGame or from queue
            return;

        ProcessQueue(true, e.Session.ConnectedTime);

        if (wasInQueue)
            QueueTimings.WithLabels("Unwaited").Observe((DateTime.UtcNow - e.Session.ConnectedTime).TotalSeconds);
    }

    /// <summary>
    ///     If possible, takes the first player in the queue and sends them into the game.
    /// </summary>
    /// <param name="isDisconnect">Is the method called on a disconnect event</param>
    /// <param name="connectedTime">Session connected time for histogram metrics</param>
    private void ProcessQueue(bool isDisconnect, DateTime connectedTime)
    {
        var players = ActualPlayersCount;
        if (isDisconnect)
            players--; // Decrease the currently disconnected session that has not yet been deleted

        var haveFreeSlot = players < _configuration.GetCVar(CCVars.SoftMaxPlayers);
        if (haveFreeSlot && _queue.Count > 0)
        {
            var session = _queue[0];
            _queue.RemoveAt(0);

            SendToGame(session);

            QueueTimings.WithLabels("Waited").Observe((DateTime.UtcNow - connectedTime).TotalSeconds);
        }

        SendUpdateMessages();
        QueueCount.Set(_queue.Count);
    }

    /// <summary>
    ///     Sends every queued player the current state of the queue.
    /// </summary>
    private void SendUpdateMessages()
    {
        for (var i = 0; i < _queue.Count; i++)
        {
            _queue[i].Channel.SendMessage(new QueueUpdateMessage
            {
                Total = _queue.Count,
                Position = i + 1,
            });
        }
    }

    private void SendToGame(ICommonSession session)
    {
        Timer.Spawn(0, () => _player.JoinGame(session));
    }

    private async Task<bool> HasPrivilegedJoin(NetUserId userId)
    {
        var isAdmin = await _db.GetAdminDataForAsync(userId) != null;
        var isWhitelisted = await _db.GetWhitelistStatusAsync(userId);
        var ticker = _entSys.GetEntitySystemOrNull<ServerGameTicker>();
        var wasInGame = ticker != null &&
                        ticker.PlayerGameStatuses.TryGetValue(userId, out var status) &&
                        status == PlayerGameStatus.JoinedGame;
        return isAdmin || isWhitelisted || wasInGame;
    }
}
