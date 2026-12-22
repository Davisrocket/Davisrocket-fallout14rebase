using Content.Server.Shuttles.Components;
using Content.Shared.Atmos; // #Cythisiax Edited - IgnitedEvent lives in Content.Shared.Atmos on Wizden
using Content.Shared.Atmos.Components; // #Cythisiax Edited - FlammableComponent moved to Shared
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.IgnitionSource; // #Cythisiax Edited - IgnitionSourceComponent moved to Shared
using Content.Shared.IgnitionSource.Components; // #Cythisiax Edited - MatchstickComponent moved to Shared
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Temperature;
using Content.Shared.Temperature.Components;

namespace Content.Server._ft14.Chemistry;

// #Cythisiax Edited - describe the joined query used to limit periodic hot-solution work.
/// <summary>
/// #Misfits Change
/// Heats solution containers on any entity that reports as hot/lit via IsHotEvent,
/// allowing normal minTemp chemistry to run inside heated containers.
///
/// #Cythisiax Edited - Wizden replaced SolutionContainerManagerComponent (an obsolete spawn-time shim that deletes itself)
/// with SolutionManagerComponent, so this system queries that one now.
///
/// #Cythisiax Edited - intersect hot-capable components with solution managers so broad
/// component types do not cause unrelated entities to be visited every half-second.
/// </summary>
public sealed partial class HeatedCigaretteReactionSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private const float UpdateInterval = 0.5f;
    private const float HeatedSolutionTemperature = 450f;
    private float _accumulator;

    // Reused each update to deduplicate entities that carry more than one
    // hot-capable component (e.g. a thruster that is also flammable).
    private readonly HashSet<EntityUid> _visited = new();

    // #Cythisiax Added - things that caught fire, so we don't look at every mob in the game to find them.
    // A slow full sweep every 10 seconds still catches anything that started out burning
    private readonly HashSet<EntityUid> _burning = new();
    private readonly List<EntityUid> _burningDone = new();
    private const float FullSweepInterval = 10f;
    private float _fullSweepAccumulator;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SolutionManagerComponent, IgnitedEvent>(OnIgnited);
    }

    private void OnIgnited(Entity<SolutionManagerComponent> ent, ref IgnitedEvent args)
    {
        _burning.Add(ent);
    }

    public override void Update(float frameTime)
    {
        _accumulator += frameTime;
        if (_accumulator < UpdateInterval)
            return;
        _accumulator = 0f;

        _visited.Clear();

        // Enumerate the (small) set of entities that can possibly be hot.
        // Each query targets one hot-capable component type; the shared _visited
        // HashSet prevents processing the same entity twice.
        // #Cythisiax Edited - intersect with solution containers before visiting broad types such as Flammable.
        ProcessHotQuery(EntityQueryEnumerator<IgnitionSourceComponent, SolutionManagerComponent>());
        ProcessHotQuery(EntityQueryEnumerator<AlwaysHotComponent, SolutionManagerComponent>());
        // #Cythisiax Changed - only the things we heard catch fire, plus a full sweep every 10 seconds as a backup
        _fullSweepAccumulator += UpdateInterval;
        if (_fullSweepAccumulator >= FullSweepInterval)
        {
            _fullSweepAccumulator = 0f;
            var flammable = EntityQueryEnumerator<FlammableComponent, SolutionManagerComponent>();
            while (flammable.MoveNext(out var uid, out var flam, out _))
            {
                if (flam.OnFire)
                    _burning.Add(uid);
            }
        }

        _burningDone.Clear();
        foreach (var uid in _burning)
        {
            if (TerminatingOrDeleted(uid)
                || !TryComp<FlammableComponent>(uid, out var flam)
                || !flam.OnFire
                || !TryComp<SolutionManagerComponent>(uid, out var manager))
            {
                _burningDone.Add(uid);
                continue;
            }

            ProcessHotEntity(uid, manager);
        }

        foreach (var uid in _burningDone)
            _burning.Remove(uid);
        ProcessHotQuery(EntityQueryEnumerator<ItemToggleHotComponent, SolutionManagerComponent>());
        ProcessHotQuery(EntityQueryEnumerator<MatchstickComponent, SolutionManagerComponent>());
        ProcessHotQuery(EntityQueryEnumerator<SmokableComponent, SolutionManagerComponent>());
        ProcessHotQuery(EntityQueryEnumerator<ThrusterComponent, SolutionManagerComponent>());
    }

    /// <summary>
    /// Iterates entities with the given hot-capable component, skipping already-visited UIDs,
    /// then checks IsHotEvent and heats any attached solution containers.
    /// </summary>
    private void ProcessHotQuery<T>(EntityQueryEnumerator<T, SolutionManagerComponent> enumerator)
        where T : IComponent
    {
        // #Cythisiax Edited - process only entities that have both a hot-capable component and a solution manager.
        while (enumerator.MoveNext(out var uid, out _, out var manager))
        {
            ProcessHotEntity(uid, manager);
        }
    }

    // #Cythisiax Changed - split out so the on fire check above can skip straight past cold mobs
    private void ProcessHotEntity(EntityUid uid, SolutionManagerComponent manager)
    {
        // Skip if already handled via a different hot-capable component.
        if (!_visited.Add(uid))
            return;

        // Ask the entity whether it is currently hot/lit.
        var isHotEvent = new IsHotEvent();
        RaiseLocalEvent(uid, isHotEvent, true);
        if (!isHotEvent.IsHot)
            return;

        // Heat every solution that is below the target temperature.
        foreach (var (_, solutionEnt) in _solution.EnumerateSolutions((uid, manager)))
        {
            if (solutionEnt.Comp.Solution.Temperature >= HeatedSolutionTemperature)
                continue;

            _solution.SetTemperature(solutionEnt, HeatedSolutionTemperature);
        }
    }
}
