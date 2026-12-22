// #Cythisiax Added - Fallout14's round end, as on the live fork: when the time is up the round simply ends. There is no
// shuttle. A round that is called early (the "no" vote, callshuttle) ends when the dust storm arrives.
using Content.Shared.CCVar;
using Content.Shared.GameTicking;

namespace Content.Server.RoundEnd;

public sealed partial class RoundEndSystem
{
    private const string F14Preset = "Fallout14";

    private static readonly TimeSpan[] F14StormReminders = { TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(2) };

    private TimeSpan _f14LastStormTimeLeft;

    public bool IsF14Round => _gameTicker.CurrentPreset?.ID == F14Preset;

    /// <summary>Ends the round when its time is up. Returns false if this is not a Fallout14 round.</summary>
    private bool UpdateF14RoundEnd()
    {
        if (!IsF14Round)
            return false;

        if (_gameTicker.RunLevel != GameRunLevel.InRound)
            return true;

        UpdateF14StormReminders();

        var minutes = _cfg.GetCVar(CCVars.EmergencyShuttleAutoCallTime);
        if (minutes > 0 && _gameTiming.CurTime >= AutoCallStartTime + TimeSpan.FromMinutes(minutes))
            EndRound();

        return true;
    }

    // one reminder each time the storm's countdown passes five and two minutes
    private void UpdateF14StormReminders()
    {
        var left = ShuttleTimeLeft ?? TimeSpan.Zero;
        foreach (var reminder in F14StormReminders)
        {
            if (left <= TimeSpan.Zero || left > reminder || _f14LastStormTimeLeft <= reminder)
                continue;

            _chatSystem.DispatchGlobalAnnouncement(
                Loc.GetString("ui-round-storm-reminder", ("minutes", (int) reminder.TotalMinutes)),
                Loc.GetString("round-end-system-shuttle-sender-announcement"),
                colorOverride: Color.Gold);
        }

        _f14LastStormTimeLeft = left;
    }

    /// <summary>
    ///     Calls off the storm if one is coming and moves the end of the round back by the extension time.
    /// </summary>
    public void ExtendRound(EntityUid? requester = null)
    {
        CancelRoundEndCountdown(requester, forceRecall: true);
        AutoCallStartTime += TimeSpan.FromMinutes(_cfg.GetCVar(CCVars.EmergencyShuttleAutoCallExtensionTime));
        RaiseLocalEvent(RoundEndSystemChangedEvent.Default);
    }
}
