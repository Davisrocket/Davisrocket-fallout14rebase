// #Cythisiax Added - the robot picker calls this once the player has picked, to spawn them for real
using Content.Shared.GameTicking;
using Content.Shared.Preferences;
using Robust.Shared.Player;

namespace Content.Server.GameTicking;

public sealed partial class ServerGameTicker
{
    /// <summary>
    /// Spawns a player who was held back for the robot picker, as long as the round is still on and they haven't joined some other way.
    /// </summary>
    public void SpawnRobotSlotPlayer(ICommonSession player, HumanoidCharacterProfile character, EntityUid station,
        string jobId, bool lateJoin, bool silent)
    {
        if (RunLevel != GameRunLevel.InRound
            || !_playerGameStatuses.TryGetValue(player.UserId, out var status)
            || status == PlayerGameStatus.JoinedGame)
        {
            return;
        }

        SpawnPlayer(player, character, station, jobId, lateJoin, silent);
    }
}
