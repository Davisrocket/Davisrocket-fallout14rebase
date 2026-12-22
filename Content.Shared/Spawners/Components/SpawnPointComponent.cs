using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared.Spawners.Components;

[RegisterComponent]
public sealed partial class SpawnPointComponent : Component, ISpawnPoint
{
    /// <summary>
    /// The job this spawn point is valid for.
    /// Null will allow all jobs to spawn here.
    /// </summary>
    [DataField("job_id")]
    public ProtoId<JobPrototype>? Job;

    /// <summary>
    /// The type of spawn point.
    /// </summary>
    [DataField("spawn_type"), ViewVariables(VVAccess.ReadWrite)]
    public SpawnPointType SpawnType { get; set; } = SpawnPointType.Unset;

    // #Cythisiax Added - fork extra_jobs: other jobs that also spawn on this point, so a new job can share an
    // existing spot without editing the map
    [DataField("extra_jobs")]
    public List<ProtoId<JobPrototype>> ExtraJobs = new();

    // #Cythisiax Added - true if this point is for that job, as its main job or one of the extras
    public bool IsForJob(ProtoId<JobPrototype>? job)
    {
        return job != null && (Job == job || ExtraJobs.Contains(job.Value));
    }

    public override string ToString()
    {
        return $"{Job} {SpawnType}";
    }
}

public enum SpawnPointType
{
    Unset = 0,
    LateJoin,
    Job,
    Observer,
}
