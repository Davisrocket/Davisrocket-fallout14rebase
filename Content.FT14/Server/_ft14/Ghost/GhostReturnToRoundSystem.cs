using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Ghost;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Ghost;

/// <summary>
/// Sends a ghost back to the lobby once they have been dead long enough.
/// </summary>
public sealed partial class GhostReturnToRoundSystem : EntitySystem
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<GhostReturnToRoundRequest>(OnReturnToRoundRequest);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
    }

    // Kept on the mind so returning to the body and ghosting again does not restart the timer.
    // Each new ghost copies it from there.
    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState is not (MobState.Dead or MobState.Alive)
            || !_mind.TryGetMind(args.Target, out _, out var mind))
        {
            return;
        }

        mind.TimeOfDeath = args.NewMobState == MobState.Dead ? _timing.RealTime : null;
    }

    private void OnReturnToRoundRequest(GhostReturnToRoundRequest msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!TryComp<GhostComponent>(session.AttachedEntity, out var ghost))
            return;

        // the ghost's time of death is kept in real time
        var timeLeft = TimeSpan.FromMinutes(_cfg.GetCVar(GhostRespawnCVars.GhostRespawnTime))
            - (_timing.RealTime - ghost.TimeOfDeath);

        string message;
        if (timeLeft <= TimeSpan.Zero)
        {
            _ticker.Respawn(session);
            _adminLog.Add(LogType.Respawn, LogImpact.Medium, $"{session.Name} returned to the lobby.");
            message = Loc.GetString("ghost-respawn-window-rules-footer");
        }
        else
        {
            message = timeLeft.Minutes > 0
                ? Loc.GetString("ghost-respawn-minutes-left", ("time", timeLeft.Minutes))
                : Loc.GetString("ghost-respawn-seconds-left", ("time", timeLeft.Seconds));
        }

        var wrapped = Loc.GetString("chat-manager-server-wrap-message", ("message", message));
        _chat.ChatMessageToOne(ChatChannel.Server, message, wrapped, default, false, session.Channel, Color.Red);
    }
}
