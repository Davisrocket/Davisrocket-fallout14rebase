using Content.Shared.GameTicking;
using Content.Shared.Roles; // #Cythisiax Added - job spawn fallback
using Content.Shared.Spawners.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes; // #Cythisiax Added - job spawn fallback
using Robust.Shared.Random;

namespace Content.Shared.Spawners.EntitySystems;

public sealed partial class SpawnPointSystem : EntitySystem
{
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private StationSystem _stationSystem = default!;
    [Dependency] private StationSpawningSystem _stationSpawning = default!;
    [Dependency] private IPrototypeManager _proto = default!; // #Cythisiax Added - job spawn fallback

    [SubscribeLocalEvent]
    private void OnPlayerSpawning(PlayerSpawningEvent args)
    {
        if (args.SpawnResult != null)
            return;

        // TODO: Cache all this if it ends up important.
        var points = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        var possiblePositions = new List<EntityCoordinates>();

        // #Cythisiax Added - fork AlwaysUseSpawner: these jobs spawn at their own job spawner mid-round too
        var alwaysUseSpawner = args.Job != null && _proto.TryIndex(args.Job, out var jobProto) && jobProto.AlwaysUseSpawner;
        var jobSpawns = new List<EntityCoordinates>();
        var jobSpawnsByJob = new Dictionary<ProtoId<JobPrototype>, List<EntityCoordinates>>();

        while (points.MoveNext(out var uid, out var spawnPoint, out var xform))
        {
            if (args.Station != null && _stationSystem.GetOwningStation(uid, xform) != args.Station)
                continue;

            RememberJobSpawn(args, spawnPoint, xform, jobSpawns, jobSpawnsByJob); // #Cythisiax Added - for AlwaysUseSpawner and the fallback, in SpawnPointSystem.F14.cs

            if (alwaysUseSpawner) // #Cythisiax Added - their own job spawners are the only candidates
                continue;

            if (_gameTicker.RunLevel == GameRunLevel.InRound && spawnPoint.SpawnType == SpawnPointType.LateJoin)
            {
                possiblePositions.Add(xform.Coordinates);
            }

            if (_gameTicker.RunLevel != GameRunLevel.InRound &&
                spawnPoint.SpawnType == SpawnPointType.Job &&
                (args.Job == null || spawnPoint.Job == null || spawnPoint.IsForJob(args.Job))) // #Cythisiax Edited - fork extra_jobs
            {
                possiblePositions.Add(xform.Coordinates);
            }
        }

        AddJobFallbackSpawns(args, possiblePositions, jobSpawns, jobSpawnsByJob); // #Cythisiax Added - job spawn fallback, in SpawnPointSystem.F14.cs

        if (possiblePositions.Count == 0)
        {
            // Ok we've still not returned, but we need to put them /somewhere/.
            // TODO: Refactor gameticker spawning code so we don't have to do this!
            var points2 = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();

            if (points2.MoveNext(out _, out var xform))
            {
                Log.Error($"Unable to pick a valid spawn point, picking random spawner as a backup.\nRunLevel: {_gameTicker.RunLevel} Station: {ToPrettyString(args.Station)} Job: {args.Job}");
                possiblePositions.Add(xform.Coordinates);
            }
            else
            {
                Log.Error($"No spawn points were available!\nRunLevel: {_gameTicker.RunLevel} Station: {ToPrettyString(args.Station)} Job: {args.Job}");
                return;
            }
        }

        var spawnLoc = _random.Pick(possiblePositions);

        args.SpawnResult = _stationSpawning.SpawnPlayerMob(
            spawnLoc,
            args.Job,
            args.HumanoidCharacterProfile,
            args.Station);
    }
}
