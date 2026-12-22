// #Cythisiax Added - the job spawn fallback, moved out of Wizden's SpawnPointSystem.cs unchanged
using System.Linq;
using Content.Shared.Roles;
using Content.Shared.Spawners.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.Spawners.EntitySystems;

public sealed partial class SpawnPointSystem
{
    private void RememberJobSpawn(PlayerSpawningEvent args,
        SpawnPointComponent spawnPoint,
        TransformComponent xform,
        List<EntityCoordinates> jobSpawns,
        Dictionary<ProtoId<JobPrototype>, List<EntityCoordinates>> jobSpawnsByJob)
    {
        // #Cythisiax Added - remember every job spawner, for AlwaysUseSpawner jobs and the fallback below
        if (spawnPoint.SpawnType == SpawnPointType.Job && spawnPoint.Job != null)
        {
            if (args.Job != null && spawnPoint.IsForJob(args.Job))
                jobSpawns.Add(xform.Coordinates);

            foreach (var spawnJob in spawnPoint.ExtraJobs.Append(spawnPoint.Job.Value))
            {
                if (!jobSpawnsByJob.TryGetValue(spawnJob, out var list))
                    jobSpawnsByJob[spawnJob] = list = new List<EntityCoordinates>();
                list.Add(xform.Coordinates);
            }
        }
    }

    private void AddJobFallbackSpawns(PlayerSpawningEvent args,
        List<EntityCoordinates> possiblePositions,
        List<EntityCoordinates> jobSpawns,
        Dictionary<ProtoId<JobPrototype>, List<EntityCoordinates>> jobSpawnsByJob)
    {
        // #Cythisiax Added - Fallout maps have no late-join points: use the job's own spawners, then a faction mate's
        if (possiblePositions.Count == 0 && args.Job != null)
        {
            possiblePositions.AddRange(jobSpawns);

            if (possiblePositions.Count == 0)
                possiblePositions.AddRange(DepartmentSpawns(args.Job.Value, jobSpawnsByJob));
        }
    }

    // #Cythisiax Added - spawners of the other jobs in this job's departments, primary departments first
    private List<EntityCoordinates> DepartmentSpawns(ProtoId<JobPrototype> job,
        Dictionary<ProtoId<JobPrototype>, List<EntityCoordinates>> jobSpawnsByJob)
    {
        var result = new List<EntityCoordinates>();
        var departments = _proto.EnumeratePrototypes<DepartmentPrototype>()
            .Where(d => d.Roles.Contains(job))
            .OrderByDescending(d => d.Primary);

        foreach (var department in departments)
        {
            foreach (var role in department.Roles)
            {
                if (jobSpawnsByJob.TryGetValue(role, out var list))
                    result.AddRange(list);
            }

            if (result.Count > 0)
                return result;
        }

        return result;
    }
}
