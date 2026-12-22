// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/JobSlotsEui.cs
// #Cythisiax Edited - rewritten onto Wizden's ServerStationJobsSystem (int? slots, ProtoId keys, no job display weight)
using System.Linq;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Server.Station.Systems;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Content.Shared.Eui;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Administration;

/// <summary>
/// Server-side EUI that exposes per-station job slot counts to admins and lets
/// them increment or decrement individual job slots without needing to select a
/// player first.
/// </summary>
public sealed partial class JobSlotsEui : BaseEui
{
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IEntityManager _entManager = default!;

    private readonly ISawmill _sawmill;
    private ServerStationJobsSystem StationJobs => _entManager.System<ServerStationJobsSystem>();
    private ServerStationSystem StationSystem => _entManager.System<ServerStationSystem>();

    // Used for station jobs that are not assigned to any department prototype.
    private const string UncategorizedDepartmentId = "Uncategorized";

    private EntityUid? _station;
    private string? _stationName;

    public JobSlotsEui()
    {
        IoCManager.InjectDependencies(this);
        _sawmill = _log.GetSawmill("admin.job_slots_eui");
    }

    public override void Opened()
    {
        base.Opened();
        RefreshStation();
        StateDirty();
    }

    // -------------------------------------------------------------------------
    // State
    // -------------------------------------------------------------------------

    private void RefreshStation()
    {
        if (Player.AttachedEntity is { Valid: true } attached &&
            StationSystem.GetOwningStation(attached) is { } owning)
        {
            _station = owning;
        }
        else
        {
            var stations = StationSystem.GetStations();
            _station = stations.Count > 0 ? stations[0].Owner : null;
        }

        if (_station is { } uid &&
            _entManager.TryGetComponent(uid, out MetaDataComponent? meta))
        {
            _stationName = meta.EntityName;
        }
        else
        {
            _stationName = null;
        }
    }

    public override EuiStateBase GetNewState()
    {
        var canManage = _admin.HasAdminFlag(Player, AdminFlags.Admin);
        var depts = new List<JobSlotDepartmentInfo>();

        if (_station == null)
            return new JobSlotsEuiState(_stationName, canManage, depts);

        var stationJobs = StationJobs.GetJobs(_station.Value);
        var stationJobIds = new HashSet<ProtoId<JobPrototype>>(
            stationJobs.Keys.Where(id => _proto.HasIndex(id)));

        // Build a job -> departments map from prototypes, then only display jobs
        // that exist on the current station (map-specific role config).
        var jobsByDepartment = new Dictionary<string, List<ProtoId<JobPrototype>>>();

        foreach (var dept in _proto.EnumeratePrototypes<DepartmentPrototype>()
                     .OrderByDescending(d => d.Weight)
                     .ThenBy(d => d.ID))
        {
            // Department role order is kept, Wizden has no per-job display weight any more.
            var roles = dept.Roles
                .Where(id => stationJobIds.Contains(id))
                .ToList();

            if (roles.Count == 0)
                continue;

            jobsByDepartment[dept.ID] = roles;
        }

        // Include station jobs that do not appear in any department prototype.
        var assignedJobs = new HashSet<ProtoId<JobPrototype>>(jobsByDepartment.SelectMany(x => x.Value));
        var uncategorized = stationJobIds
            .Where(id => !assignedJobs.Contains(id))
            .OrderBy(id => id.Id, StringComparer.Ordinal)
            .ToList();

        if (uncategorized.Count > 0)
            jobsByDepartment[UncategorizedDepartmentId] = uncategorized;

        var orderedDepartmentIds = jobsByDepartment.Keys
            .OrderByDescending(GetDepartmentWeight)
            .ThenBy(id => id, StringComparer.Ordinal)
            .ToList();

        foreach (var deptId in orderedDepartmentIds)
        {
            var sortedRoles = jobsByDepartment[deptId];

            var jobs = new List<JobSlotInfo>();
            foreach (var jobId in sortedRoles)
            {
                int? slots = null;
                var hasCfg = false;

                if (StationJobs.TryGetJobSlot(_station.Value, jobId.Id, out var slotData))
                {
                    hasCfg = true;
                    slots = slotData;
                }

                jobs.Add(new JobSlotInfo(jobId, slots, hasCfg));
            }

            if (jobs.Count == 0)
                continue;

            depts.Add(new JobSlotDepartmentInfo(deptId, jobs));
        }

        return new JobSlotsEuiState(_stationName, canManage, depts);
    }

    private int GetDepartmentWeight(string departmentId)
    {
        if (_proto.TryIndex<DepartmentPrototype>(departmentId, out var dept))
            return dept.Weight;

        // Keep synthetic / unknown groups after real departments.
        return int.MinValue;
    }

    // -------------------------------------------------------------------------
    // Message handling
    // -------------------------------------------------------------------------

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        // Whitelist flag not universally assigned; gate on Admin instead.
        if (!_admin.HasAdminFlag(Player, AdminFlags.Admin))
        {
            _sawmill.Warning($"{Player.Name} ({Player.UserId}) tried to use job slots EUI without Admin flag");
            return;
        }

        if (msg is not AdjustJobSlotsMessage adjust)
            return;

        HandleAdjust(adjust.Job, adjust.Delta);
    }

    private void HandleAdjust(ProtoId<JobPrototype> job, int delta)
    {
        if (_station == null || !_proto.HasIndex(job) || delta == 0)
            return;

        if (!StationJobs.TryAdjustJobSlot(_station.Value, job.Id, delta, createSlot: true, clamp: true))
            return;

        _sawmill.Info($"{Player.Name} ({Player.UserId}) adjusted slots for {job} by {delta:+#;-#} on station {_stationName ?? _station.Value.ToString()}");
        StateDirty();
    }
}
