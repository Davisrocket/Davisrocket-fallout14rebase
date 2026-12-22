// #Cythisiax Added - Admin commands to load the train and send it to the Glowing Sea, the random town, the War Zone or back to Wendover.
using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared._ft14.Train;
using Robust.Shared.Console;

namespace Content.Server._ft14.Train;

/// <summary>
/// Loads the train at every spawner that has none. It rolls to the Wendover station and parks there.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class StartTrainCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "starttrain";
    public string Description => "Loads the train in the west tunnel. It rolls to the Wendover station and parks there.";
    public string Help => "Usage: starttrain. Loads a train at every train spawner that has none out."; // #Cythisiax Edited

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var system = _entManager.System<TrainSystem>();
        var query = _entManager.AllEntityQueryEnumerator<TrainSpawnerComponent, TrainWaypointComponent>();
        var spawners = 0;
        while (query.MoveNext(out var uid, out var spawner, out var waypoint))
        {
            spawners++;
            if (system.HasTrain(spawner))
            {
                shell.WriteLine($"{_entManager.ToPrettyString(uid)} already has {_entManager.ToPrettyString(spawner.Train!.Value)} out");
                continue;
            }

            var train = system.SpawnTrain((uid, spawner, waypoint));
            shell.WriteLine(train != null
                ? $"Loaded {_entManager.ToPrettyString(train.Value)}, it will park at the Wendover station shortly"
                : $"Could not load a train at {_entManager.ToPrettyString(uid)}");
        }

        if (spawners == 0)
            shell.WriteLine("No train spawners on any loaded map.");
    }
}

/// <summary>
/// Sends the train to the Glowing Sea station. It parks there until it's sent somewhere else.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class TrainSeaCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "trainsea";
    public string Description => "Sends the train to the Glowing Sea. It parks there until it's sent somewhere else.";
    public string Help => "Usage: trainsea. Same as the Glowing Sea button on the Staff tab train panel."; // #Cythisiax Edited

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        TrainTripCommandHelper.Send(_entManager, shell, TrainPlace.GlowingSea);
    }
}

/// <summary>
/// Sends the train to the War Zone station. It parks there until it's sent somewhere else.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class TrainWarCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "trainwar";
    public string Description => "Sends the train to the War Zone. It parks there until it's sent somewhere else.";
    public string Help => "Usage: trainwar. Same as the War Zone button on the Staff tab train panel."; // #Cythisiax Edited

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        TrainTripCommandHelper.Send(_entManager, shell, TrainPlace.WarZone);
    }
}

// #Cythisiax Added - Sends the train down the branch line to a fresh random town.
/// <summary>
/// Sends the train to the random town station. It parks there until it's sent somewhere else.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class TrainTownCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "traintown";
    public string Description => "Sends the train down the branch line off Wendover to a fresh random town, one not used yet this round. It parks there until it's sent somewhere else.";
    public string Help => "Usage: traintown. Same as the random town button on the Staff tab train panel."; // #Cythisiax Edited

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        TrainTripCommandHelper.Send(_entManager, shell, TrainPlace.RandomTown);
    }
}

// #Cythisiax Added - Brings the train back to Wendover, same as the Wendover button on the train panel.
/// <summary>
/// Sends the train to the Wendover station. It parks there until it's sent somewhere else.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class TrainHomeCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "trainhome";
    public string Description => "Brings the train back to the Wendover station from anywhere. It parks there until it's sent somewhere else.";
    public string Help => "Usage: trainhome. Same as the Wendover button on the Staff tab train panel."; // #Cythisiax Edited

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        TrainTripCommandHelper.Send(_entManager, shell, TrainPlace.Wendover);
    }
}

/// <summary>
/// Shared bit for the trip commands and the train panel. Tries every train and says how it went.
/// </summary>
public static partial class TrainTripCommandHelper
{
    public static void Send(IEntityManager entManager, IConsoleShell shell, TrainPlace place)
    {
        foreach (var line in Send(entManager, place))
        {
            shell.WriteLine(line);
        }
    }

    /// <summary>
    /// Sends every train to the place and gives back one line per train saying how it went.
    /// </summary>
    public static List<string> Send(IEntityManager entManager, TrainPlace place)
    {
        // #Cythisiax Edited - wording comes from the locale file, and the countdown says the real time left
        var lines = new List<string>();
        var where = TrainSystem.PlaceName(place);
        var system = entManager.System<TrainSystem>();
        var query = entManager.AllEntityQueryEnumerator<TrainComponent>();
        while (query.MoveNext(out var uid, out var train))
        {
            var name = entManager.ToPrettyString(uid).ToString();
            var result = system.SendTo((uid, train), place);
            lines.Add(result switch
            {
                TrainTripResult.Sent => Loc.GetString("train-trip-sent", ("train", name), ("place", where)),
                TrainTripResult.AlreadyThere => Loc.GetString("train-trip-already", ("train", name), ("place", where)),
                TrainTripResult.NoDestination => Loc.GetString("train-trip-no-station", ("train", name), ("place", where)),
                TrainTripResult.NoTownsLeft => Loc.GetString("train-trip-no-towns", ("train", name)),
                TrainTripResult.Countdown => Loc.GetString("train-trip-countdown", ("train", name),
                    ("place", train.CountdownPlace is { } next ? TrainSystem.PlaceName(next) : where),
                    ("seconds", system.CountdownSecondsLeft(train) ?? 60)),
                _ => Loc.GetString("train-trip-busy", ("train", name)),
            });
        }

        if (lines.Count == 0)
            lines.Add(Loc.GetString("train-trip-no-train"));

        return lines;
    }
}
