// #Misfits Change: Broadcasts round auto-call deadline to all connected clients.
using Content.Server.GameTicking;
using Content.Server.RoundEnd;
using Content.Shared._ft14.RoundTimer;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Robust.Shared.Configuration;

namespace Content.Server._ft14.RoundTimer;

/// <summary>
///     Watches <see cref="RoundEndSystem"/> for deadline changes and periodically broadcasts
///     the current auto-call deadline to all clients so they can display a round timer.
/// </summary>
public sealed partial class RoundTimerBroadcastSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private GameTicker _ticker = default!;

    private TimeSpan _lastBroadcastDeadline;
    private float _rebroadcastTimer;

    // #Cythisiax Added - Wizden's RoundEndSystem keeps _autoCalledBefore private (the fork exposed it).
    // The auto-call is the only thing that starts a countdown without a player, so a countdown seen after the
    // auto-call window ran out marks it. A manual shuttle call also marks it, the extension time is used from then on.
    private bool _autoCalledBefore;

    /// <summary>Whether the round already went through one auto-call, so the extension time applies.</summary>
    public bool AutoCalledBefore => _autoCalledBefore;

    /// <summary>Seconds between periodic re-broadcasts (handles late joiners).</summary>
    private const float RebroadcastInterval = 5f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _lastBroadcastDeadline = TimeSpan.Zero;
            _rebroadcastTimer = 0;
            _autoCalledBefore = false;
        });

        SubscribeLocalEvent<RoundEndSystemChangedEvent>(_ =>
        {
            if (_roundEnd.ExpectedCountdownEnd != null)
                _autoCalledBefore = true;
        });
    }

    public int GetAutoCallMinutes()
    {
        // #Cythisiax Fixed - a Fallout14 round has one end time that extensions move, calling the storm does not change it
        return _autoCalledBefore && !_roundEnd.IsF14Round
            ? _cfg.GetCVar(CCVars.EmergencyShuttleAutoCallExtensionTime)
            : _cfg.GetCVar(CCVars.EmergencyShuttleAutoCallTime);
    }

    private TimeSpan ComputeDeadline()
    {
        var mins = GetAutoCallMinutes();

        if (mins == 0)
            return TimeSpan.Zero;

        return _roundEnd.AutoCallStartTime + TimeSpan.FromMinutes(mins);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_ticker.RunLevel != GameRunLevel.InRound)
        {
            _lastBroadcastDeadline = TimeSpan.Zero;
            return;
        }

        var deadline = ComputeDeadline();

        // Broadcast immediately if deadline changed.
        if (deadline != _lastBroadcastDeadline)
        {
            _lastBroadcastDeadline = deadline;
            RaiseNetworkEvent(new RoundTimerUpdatedEvent(deadline));
            _rebroadcastTimer = 0;
            return;
        }

        // Periodic re-broadcast for late joiners.
        _rebroadcastTimer += frameTime;
        if (_rebroadcastTimer >= RebroadcastInterval)
        {
            _rebroadcastTimer = 0;
            RaiseNetworkEvent(new RoundTimerUpdatedEvent(deadline));
        }
    }
}
