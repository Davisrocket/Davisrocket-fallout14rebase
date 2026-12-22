// #Cythisiax Added - Wendover train. Admin command to check on trains, send them places or load one now.
using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared._ft14.Train;
using Robust.Shared.Console;

namespace Content.Server._ft14.Train;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class TrainCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "train";
    // #Cythisiax Edited - mentions every stop, Mohave and the random town too
    public string Description => "Lists trains, loads a train at every spawner that has none, sends trains to the War Zone, Wendover, the Glowing Sea, Mohave Valley or a random town, or straight to the end of round station.";
    public string Help => "train list | train spawn | train go <warzone|wendover|glowingsea|mohave|randomtown> | train eorg";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var system = _entManager.System<TrainSystem>();
        var mode = args.Length > 0 ? args[0].ToLowerInvariant() : "list";

        switch (mode)
        {
            case "list":
            {
                var query = _entManager.AllEntityQueryEnumerator<TrainComponent, TransformComponent>();
                var found = false;
                while (query.MoveNext(out var uid, out var train, out var xform))
                {
                    found = true;
                    var target = train.Target is { } t ? _entManager.ToPrettyString(t).ToString() : "nothing";
                    var state = train.Finished ? "done at the end of round station"
                        : system.Describe(train).Status;
                    var destination = train.Destination is { } d ? _entManager.ToPrettyString(d).ToString() : "nowhere";
                    shell.WriteLine($"{_entManager.ToPrettyString(uid)} route {train.Route} on map {xform.MapID} {state} next marker {target} final stop {destination}");
                }

                if (!found)
                    shell.WriteLine("No trains right now.");
                break;
            }
            case "spawn":
            {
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
                        ? $"Loaded {_entManager.ToPrettyString(train.Value)} at {_entManager.ToPrettyString(uid)}"
                        : $"Could not load a train at {_entManager.ToPrettyString(uid)}");
                }

                if (spawners == 0)
                    shell.WriteLine("No train spawners on any loaded map.");
                break;
            }
            case "eorg":
            {
                var query = _entManager.AllEntityQueryEnumerator<TrainComponent>();
                var trains = 0;
                while (query.MoveNext(out var uid, out var train))
                {
                    trains++;
                    var name = _entManager.ToPrettyString(uid);
                    shell.WriteLine(system.SendToRoundEndStation((uid, train)) switch
                    {
                        TrainRoundEndResult.Sent => $"{name} is jumping to the end of round station",
                        TrainRoundEndResult.Queued => $"{name} is mid jump, it will head to the end of round station as soon as it lands",
                        TrainRoundEndResult.AlreadyThere => $"{name} is already parked at the end of round station",
                        _ => $"{name} could not go, no end of round station is loaded for route {train.Route}",
                    });
                }

                if (trains == 0)
                    shell.WriteLine("No trains right now.");
                break;
            }
            case "go":
            {
                TrainPlace? place = args.Length < 2 ? null : args[1].ToLowerInvariant() switch
                {
                    "war" or "warzone" => TrainPlace.WarZone,
                    "wendover" or "home" => TrainPlace.Wendover,
                    "sea" or "glowingsea" => TrainPlace.GlowingSea,
                    "town" or "random" or "randomtown" => TrainPlace.RandomTown, // #Cythisiax Added
                    "mohave" or "mohavevalley" or "needles" => TrainPlace.Mohave, // #Cythisiax Added
                    _ => null,
                };

                if (place is not { } where)
                {
                    shell.WriteError("Say where, for example train go warzone, train go wendover, train go glowingsea, train go randomtown or train go mohave");
                    break;
                }

                TrainTripCommandHelper.Send(_entManager, shell, where);
                break;
            }
            default:
                shell.WriteError(Help);
                break;
        }
    }
}
