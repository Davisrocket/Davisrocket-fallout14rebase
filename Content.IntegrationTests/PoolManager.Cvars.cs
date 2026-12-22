#nullable enable
using Content.Shared.CCVar;

namespace Content.IntegrationTests;

// Partial class containing test cvars
// This could probably be merged into the main file, but I'm keeping it separate to reduce
// conflicts for forks.
public static partial class PoolManager
{
    public static readonly (string cvar, string value)[] TestCvars =
    {
        // @formatter:off
        (CCVars.DatabaseSynchronous.Name,     "true"),
        (CCVars.DatabaseSnapshot.Name,        "true"),
        (CCVars.DatabaseSqliteDelay.Name,     "0"),
        (CCVars.HolidaysEnabled.Name,         "false"),
        (CCVars.GameMap.Name,                 TestMap),
        (CCVars.AdminLogsQueueSendDelay.Name, "0"),
        (CCVars.NPCMaxUpdates.Name,           "999999"),
        (CCVars.GameRoleTimers.Name,          "false"),
        (CCVars.GameRoleLoadoutTimers.Name,   "false"),
        (CCVars.GameRoleWhitelist.Name,       "false"),
        (CCVars.GridFill.Name,                "false"),
        (CCVars.PreloadGrids.Name,            "false"),
        (CCVars.ArrivalsShuttles.Name,        "false"),
        (CCVars.EmergencyShuttleEnabled.Name, "false"),
        (CCVars.ProcgenPreload.Name,          "false"),
        (CCVars.GameDummyTicker.Name, "true"),
        (CCVars.GameLobbyEnabled.Name, "false"),
        (CCVars.ConfigPresetDevelopment.Name, "false"),
        (CCVars.AdminLogsEnabled.Name, "false"),
        (CCVars.AutosaveEnabled.Name, "false"),
        (CCVars.PathfindingEnabled.Name, "false"),
        (CCVars.InteractionRateLimitCount.Name, "9999999"),
        (CCVars.InteractionRateLimitPeriod.Name, "0.1"),
        (CCVars.MovementMobPushing.Name, "false"),
        (CCVars.ResourceUploadingStoreDeletionDays.Name, "0"),
        (CCVars.NewCharacterJobs.Name, "Passenger"), // #Cythisiax Added - F14 defaults new characters to Wastelander; Wizden test stations only have Passenger
        (Content.Shared._ft14.CCVar.PerformanceCVars.AtmosSimulated.Name, "true"), // #Cythisiax Added - F14 turns the gas simulation off; the atmos tests are about that simulation
        (Content.Shared._ft14.CCVar.PerformanceCVars.Suffocation.Name, "true"), // #Cythisiax Added - F14 lets conscious mobs go without air; the breathing tests need it on
        (CCVars.MisfitsDiscordLinkEnabled.Name, "false"), // #Cythisiax Added - tests have no Discord bot; the F14 link gates stay off like other external services
        (Robust.Shared.CVars.NetPredictTickBias.Name, "1"), // #Cythisiax Added - F14 MisfitsNetworkDefaultsSystem raises the client default to 2; tests expect the engine default
    };
}
