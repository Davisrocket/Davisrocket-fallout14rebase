// #Cythisiax Added - admin command to jump the day and night clock on a map for live sun shadow tuning
using Content.Server._ft14.ZLevels.Core;
using Content.Server.Administration;
using Content.Shared._ft14.DayNightCycle;
using Content.Shared.Administration;
using Content.Shared.GameTicking;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Robust.Shared.Console;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._ft14.DayNightCycle;

[AdminCommand(AdminFlags.Fun)]
public sealed partial class SunTimeCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    public string Command => "suntime";
    public string Description => "Moves a map day and night LightCycle offset to a named time or normalized 0 to 1 phase.";
    public string Help => "Usage suntime <dawn|morning|noon|afternoon|sunset|night|reset|0.0-1.0> [mapId]";

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
        {
            return CompletionResult.FromHintOptions(
                new[] { "dawn", "morning", "noon", "afternoon", "sunset", "night", "reset" },
                "preset or 0.0 to 1.0");
        }

        if (args.Length == 2)
            return CompletionResult.FromHintOptions(CompletionHelper.MapIds(_entManager), "mapId");

        return CompletionResult.Empty;
    }

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            shell.WriteError(Help);
            return;
        }

        var mapSys = _entManager.System<SharedMapSystem>();
        var xformSys = _entManager.System<SharedTransformSystem>();
        var ticker = _entManager.System<GameTicker>();
        var meta = _entManager.System<MetaDataSystem>();

        MapId mapId;
        if (args.Length == 2)
        {
            if (!int.TryParse(args[1], out var rawMapId))
            {
                shell.WriteError($"Invalid map id {args[1]}");
                return;
            }

            mapId = new MapId(rawMapId);
        }
        else if (shell.Player?.AttachedEntity is { } playerEnt)
        {
            mapId = xformSys.GetMapId(playerEnt);
        }
        else
        {
            shell.WriteError("Provide a mapId when running from the server console.");
            return;
        }

        if (!mapSys.TryGetMap(mapId, out var mapUid))
        {
            shell.WriteError($"Map {mapId} was not found.");
            return;
        }

        if (!_entManager.TryGetComponent<DayNightCycleComponent>(mapUid.Value, out var dayNight)
            || !_entManager.TryGetComponent<LightCycleComponent>(mapUid.Value, out var cycle))
        {
            shell.WriteError($"Map {mapId} does not have DayNightCycle and LightCycle components.");
            return;
        }

        var durationSeconds = cycle.Duration.TotalSeconds;
        if (durationSeconds <= 0d)
        {
            shell.WriteError($"Map {mapId} has a non-positive LightCycle duration.");
            return;
        }

        float targetCycle;
        var token = args[0].ToLowerInvariant();
        switch (token)
        {
            case "dawn":
                targetCycle = 0.02f;
                break;
            case "morning":
                targetCycle = 0.16f;
                break;
            case "noon":
                targetCycle = 0.33f;
                break;
            case "afternoon":
                targetCycle = 0.50f;
                break;
            case "sunset":
                targetCycle = 0.63f;
                break;
            case "night":
                targetCycle = 0.82f;
                break;
            case "reset":
                var resetOffset = TimeSpan.FromSeconds(dayNight.StartOffset * durationSeconds);
                SetAllFloors(mapUid.Value, resetOffset);
                shell.WriteLine($"Reset map {mapId} day and night offset to StartOffset ({dayNight.StartOffset:F3}).");
                return;
            default:
                if (!float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                {
                    shell.WriteError(Help);
                    return;
                }

                targetCycle = parsed - MathF.Floor(parsed);
                break;
        }

        var pausedTime = meta.GetPauseTime(mapUid.Value);
        var elapsed = _timing.CurTime.Subtract(ticker.RoundStartTimeSpan).Subtract(pausedTime);
        var targetTime = TimeSpan.FromSeconds(targetCycle * durationSeconds);
        var newOffset = targetTime - elapsed;
        while (newOffset < TimeSpan.Zero)
            newOffset += cycle.Duration;

        SetAllFloors(mapUid.Value, newOffset);
        shell.WriteLine($"Set map {mapId} cycle phase to {targetCycle:F3} ({token}).");
    }

    // #Cythisiax Fixed - only the floor you stood on changed time, now every floor above and below goes with it
    private void SetAllFloors(EntityUid mapUid, TimeSpan offset)
    {
        var lights = _entManager.System<SharedLightCycleSystem>();
        if (_entManager.TryGetComponent<LightCycleComponent>(mapUid, out var own))
            lights.SetOffset((mapUid, own), offset);

        if (!_entManager.System<CMUZLevelsSystem>().TryGetZNetwork(mapUid, out var network))
            return;

        foreach (var floor in network.Value.Comp.ZLevels.Values)
        {
            if (floor is { } uid && uid != mapUid && _entManager.TryGetComponent<LightCycleComponent>(uid, out var cycle))
                lights.SetOffset((uid, cycle), offset);
        }
    }
}
