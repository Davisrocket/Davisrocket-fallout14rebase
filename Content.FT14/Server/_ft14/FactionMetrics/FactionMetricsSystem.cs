// #Cythisiax Added - ported 1:1 from fallout14 Content.Server/GameTicking/GameTicker.FactionMetrics.cs (a GameTicker
// partial there; its own system here so Wizden's ticker stays untouched): reports current player population by job
// faction to Prometheus.
using System.Linq;
using Content.Server.GameTicking;
using Content.Server.Roles.Jobs;
using Content.Shared.GameTicking;
using Content.Shared.Mobs.Systems;
using Content.Shared.Players;
using Content.Shared.Roles;
using Prometheus;
using Robust.Server.DataMetrics;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.FactionMetrics;

public sealed partial class FactionMetricsSystem : EntitySystem
{
    [Dependency] private IMetricsManager _metrics = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private JobSystem _jobs = default!;

    private static readonly Gauge FactionPlayerCountMetric = Metrics.CreateGauge(
        "ss14_faction_player_count",
        "Connected players currently alive or critical in the round, grouped by their job faction.",
        "faction");

    public override void Initialize()
    {
        base.Initialize();
        _metrics.UpdateMetrics += UpdateFactionMetrics;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _metrics.UpdateMetrics -= UpdateFactionMetrics;
    }

    private void UpdateFactionMetrics()
    {
        var counts = new Dictionary<string, int>();
        var jobFactions = new Dictionary<string, string>();

        // Keep a zero series for every faction, even when it has no players.
        // Robot and mutant departments overlap actual factions, so use them only as a fallback.
        foreach (var department in _prototypeManager.EnumeratePrototypes<DepartmentPrototype>()
                     .OrderBy(department => department.ID, StringComparer.Ordinal))
        {
            // As the fork: departments left at the NoFaction default are skipped, except Wastelander.
            if (department.UICategory == DepartmentUICategory.NoFaction && department.ID != "Wastelander")
                continue;

            var faction = CanonicalFaction(department.ID);
            counts.TryAdd(faction, 0);

            foreach (var role in department.Roles)
            {
                if (!jobFactions.TryGetValue(role.Id, out var existing) ||
                    existing is "Robots" or "FEVMutants")
                    jobFactions[role.Id] = faction;
            }
        }

        // C-27's faction postings share one department, but belong in their posted faction.
        jobFactions["C27NCR"] = "NCR";
        jobFactions["C27BoS"] = "BrotherhoodOfSteel";

        if (_ticker.RunLevel == GameRunLevel.InRound)
        {
            foreach (var session in _playerManager.Sessions)
            {
                if (session.Status != SessionStatus.InGame ||
                    !_ticker.UserHasJoinedGame(session) ||
                    session.AttachedEntity is not { } attached ||
                    (!_mobState.IsAlive(attached) && !_mobState.IsCritical(attached)) ||
                    session.GetMind() is not { } mind ||
                    !_jobs.MindTryGetJob(mind, out var job) ||
                    !jobFactions.TryGetValue(job.ID, out var faction))
                    continue;

                counts[faction]++;
            }
        }

        foreach (var (faction, count) in counts)
            FactionPlayerCountMetric.WithLabels(faction).Set(count);
    }

    private static string CanonicalFaction(string departmentId)
    {
        return departmentId switch
        {
            // Rangers keep their own series: they are a MinorFaction department, not an NCR sub-department.
            "MilitaryPolice" or "OSI" => "NCR",
            "BrotherhoodOfSteelLancers" or "BoSPersonalWhitelist" => "BrotherhoodOfSteel",
            _ => departmentId,
        };
    }
}
