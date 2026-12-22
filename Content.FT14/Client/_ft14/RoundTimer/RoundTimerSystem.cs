// #Misfits Change: Client-side round timer in the OS window title bar.
using Content.Shared._ft14.RoundTimer;
using Content.Shared.CCVar;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client._ft14.RoundTimer;

/// <summary>
///     Listens for <see cref="RoundTimerUpdatedEvent"/> from the server and appends
///     a round-end countdown to the OS window title bar.
/// </summary>
public sealed partial class RoundTimerSystem : EntitySystem
{
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameController _gameController = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private TimeSpan _deadline;

    // #Cythisiax Added - Wizden's TitleWindowManager owns the title, only write when the text changes
    private string? _lastTitle;
    private bool _wasShowing;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<RoundTimerUpdatedEvent>(OnRoundTimerUpdated);
    }

    private void OnRoundTimerUpdated(RoundTimerUpdatedEvent ev)
    {
        _deadline = ev.Deadline;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_deadline == TimeSpan.Zero)
        {
            // Hand the title back once, TitleWindowManager does not rewrite it on its own.
            if (_wasShowing)
            {
                _wasShowing = false;
                _lastTitle = null;
                _clyde.SetWindowTitle(GetBaseTitle());
            }

            return;
        }

        var remaining = _deadline - _gameTiming.CurTime;
        if (remaining < TimeSpan.Zero)
            remaining = TimeSpan.Zero;

        var hours = (int) remaining.TotalHours;
        var minutes = remaining.Minutes;
        var seconds = remaining.Seconds;
        var title = $"{GetBaseTitle()} - Round End: {hours}:{minutes:D2}:{seconds:D2}";

        _wasShowing = true;
        if (title == _lastTitle)
            return;

        _lastTitle = title;
        _clyde.SetWindowTitle(title);
    }

    private string GetBaseTitle()
    {
        var title = _gameController.GameTitle();
        return _cfg.GetCVar(CCVars.GameHostnameInTitlebar)
            ? _cfg.GetCVar(CVars.GameHostName) + " - " + title
            : title;
    }
}
