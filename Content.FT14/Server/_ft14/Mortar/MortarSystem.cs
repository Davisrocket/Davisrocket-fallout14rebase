using Content.Server._ft14.Weapons.Ranged.Flamer;
using Content.Server._ft14.WastelandMap; // #Cythisiax Added - the aiming map picture
using Content.Server.Chemistry.EntitySystems; // #Cythisiax Fixed - Wizden namespace
using Content.Server.Emp;
using Content.Shared.Explosion.Components; // #Cythisiax Fixed - ExplosiveComponent is Shared in Wizden
using Content.Server.Explosion.EntitySystems;
using Content.Server.Fluids.EntitySystems;
using Content.Shared.Light.Components; // #Cythisiax Fixed - ExpendableLight is Shared in Wizden
using Content.Shared.Light.EntitySystems; // #Cythisiax Fixed - ExpendableLight is Shared in Wizden
using Content.Shared._ft14.Mortar;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems; // #Cythisiax Fixed - DamageableSystem namespace
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;

namespace Content.Server._ft14.Mortar;

public sealed partial class MortarSystem : SharedMortarSystem
{
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private EmpSystem _emp = default!;
    [Dependency] private FlamerLineSystem _flamer = default!;
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private SolutionContainerSystem _solution = default!;
    [Dependency] private ExpendableLightSystem _expendableLight = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private TurfSystem _turf = default!; // #Cythisiax Fixed - Wizden tile lookups live on TurfSystem
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private WastelandMapSystem _wastelandMap = default!; // #Cythisiax Added - the aiming map picture
    [Dependency] private SharedUserInterfaceSystem _ui = default!; // #Cythisiax Added

    /// Seconds a shell payload lingers after burning out before it despawns.

    private const float DespawnGrace = 2f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MortarShellComponent, MortarShellLandEvent>(OnShellLand);
        SubscribeLocalEvent<MortarChemicalShellComponent, MortarShellLandEvent>(OnChemicalShellLand);
        SubscribeLocalEvent<MortarComponent, BoundUIOpenedEvent>(OnMortarUiOpened); // #Cythisiax Added
    }

    /// #Cythisiax Added - opening the mortar window sends the bare map for aiming, or an empty one so the
    /// window hides the map when the mortar is somewhere without a picture

    private void OnMortarUiOpened(Entity<MortarComponent> mortar, ref BoundUIOpenedEvent args)
    {
        if (!Equals(args.UiKey, MortarUiKey.Key))
            return;

        var mapId = Transform(mortar).MapID;
        MortarMapBuiState state;
        if (mortar.Comp.AimMapConfig is { } configId &&
            _wastelandMap.TryGetMortarMap(mapId, configId, out var texture, out var bounds, out var regions))
        {
            state = new MortarMapBuiState(texture.ToString(), bounds.Left, bounds.Bottom, bounds.Right, bounds.Top, regions);
        }
        else
        {
            state = new MortarMapBuiState(string.Empty, 0, 0, 0, 0, []);
        }

        _ui.SetUiState(mortar.Owner, MortarUiKey.Key, state);
    }

    private void OnShellLand(Entity<MortarShellComponent> shell, ref MortarShellLandEvent args)
    {
        if (shell.Comp.FireTilePrototype is { } fire)
            _flamer.SpawnDiamond(fire, args.Coordinates, shell.Comp.FireRange);

        if (shell.Comp.Emp is { } emp)
            _emp.EmpPulse(_transform.ToMapCoordinates(args.Coordinates), emp.Range, emp.EnergyConsumption, TimeSpan.FromSeconds(emp.DisableDuration)); // #Cythisiax Fixed - Wizden takes a TimeSpan

        if (shell.Comp.Smoke == null &&
            shell.Comp.Emp == null &&
            shell.Comp.ImpactSpawn == null &&
            shell.Comp.ImpactCamera == null &&
            shell.Comp.Radiation == null &&
            shell.Comp.KineticDamage == null)
        {
            return;
        }

        if (!TryGetImpactTile(args.Coordinates, out var tile))
            return;

        if (shell.Comp.KineticDamage is { } kinetic)
            StrikeTile(kinetic, tile, shell.Owner);

        if (shell.Comp.Radiation is { } radiation)
            SpawnRadiation(radiation, tile);

        if (shell.Comp.Smoke is { } smoke)
            SpawnSmoke(smoke, tile);

        if (shell.Comp.ImpactCamera is { } camera && args.Mortar is { } mortar)
            SpawnImpactCamera(mortar, camera, tile);

        if (shell.Comp.ImpactSpawn is { } spawn)
        {
            var ent = Spawn(spawn.Id, tile);
            if (TryComp(ent, out ExpendableLightComponent? light))
            {
                _expendableLight.TryActivate((ent, light), ent); // #Cythisiax Fixed - Wizden needs a user

                // Cleaned up on the light's own burn time, so the two cannot drift apart.
                // #Cythisiax Fixed - Wizden durations are TimeSpans, the despawn lifetime is seconds
                EnsureComp<TimedDespawnComponent>(ent).Lifetime =
                    (float) (light.GlowDuration + light.FadeOutDuration).TotalSeconds + DespawnGrace;
            }
        }
    }

    /// Hits everything on the impact tile, and nothing outside it.

    private void StrikeTile(DamageSpecifier damage, EntityCoordinates tile, EntityUid shell)
    {
        foreach (var uid in _turf.GetEntitiesInTile(tile, LookupFlags.Static | LookupFlags.Dynamic)) // #Cythisiax Fixed - Wizden API
        {
            if (uid == shell)
                continue;

            _damageable.TryChangeDamage(uid, damage, origin: shell);
        }
    }

    /// Scatters the radioactive filler over the impact area, out to the payload's radius.

    private void SpawnRadiation(MortarRadiationPayload payload, EntityCoordinates tile)
    {
        var offsets = new List<Vector2i>();
        for (var x = -payload.Range; x <= payload.Range; x++)
        {
            for (var y = -payload.Range; y <= payload.Range; y++)
            {
                if (Math.Abs(x) + Math.Abs(y) <= payload.Range)
                    offsets.Add(new Vector2i(x, y));
            }
        }

        _random.Shuffle(offsets);

        for (var i = 0; i < Math.Min(payload.Count, offsets.Count); i++)
        {
            var splatter = Spawn(payload.Prototype.Id, tile.Offset(offsets[i]));
            _transform.SetLocalRotation(Transform(splatter), _random.NextAngle());
            EnsureComp<TimedDespawnComponent>(splatter).Lifetime = payload.Duration;
        }
    }

    /// Leaves a camera on the impact tile for the mortar that fired the round.

    private void SpawnImpactCamera(EntityUid mortarUid, EntProtoId prototype, EntityCoordinates tile)
    {
        if (!TryComp(mortarUid, out MortarComponent? mortar))
            return;

        var camera = Spawn(prototype.Id, tile);
        if (!HasComp<MortarImpactCameraComponent>(camera))
        {
            Log.Error($"Mortar camera prototype {prototype} was missing {nameof(MortarImpactCameraComponent)}");
            Del(camera);
            return;
        }

        if (mortar.ImpactCamera is { } previous)
            QueueDel(previous);

        mortar.ImpactCamera = camera;
        Dirty(mortarUid, mortar);
    }

    /// Impact points are map relative, so floor spawns resolve to the grid that was hit.

    private bool TryGetImpactTile(EntityCoordinates coordinates, out EntityCoordinates tile)
    {
        tile = default;

        var map = _transform.ToMapCoordinates(coordinates);
        if (!_map.TryFindGridAt(map, out var gridUid, out var grid))
            return false;

        tile = _map.MapToGrid(gridUid, map);

        if (!_map.TryGetTileRef(gridUid, grid, tile, out var tileRef) || _turf.IsSpace(tileRef)) // #Cythisiax Fixed - Wizden API
            return false;

        return true;
    }

    private void SpawnSmoke(MortarSmokePayload payload, EntityCoordinates coordinates)
    {
        SpawnSmoke(payload.Prototype, coordinates, payload.Solution, payload.Duration, payload.Spread);
    }

    private void SpawnSmoke(EntProtoId prototype, EntityCoordinates coordinates, Solution solution, float duration, int spread)
    {
        var ent = Spawn(prototype.Id, coordinates);
        if (!TryComp(ent, out SmokeComponent? smoke))
        {
            Log.Error($"Mortar smoke prototype {prototype} was missing {nameof(SmokeComponent)}");
            Del(ent);
            return;
        }

        // Cloned because the cloud takes ownership of the solution and spreads copies of it around.
        _smoke.StartSmoke(ent, solution.Clone(), duration, spread, smoke);
    }

    /// Pours one beaker into the other, reacts them, and releases what is left.

    private void OnChemicalShellLand(Entity<MortarChemicalShellComponent> shell, ref MortarShellLandEvent args)
    {
        if (shell.Comp.BeakerSlotA.Item is not { } beakerA ||
            shell.Comp.BeakerSlotB.Item is not { } beakerB ||
            !TryComp(beakerA, out FitsInDispenserComponent? fitsA) ||
            !TryComp(beakerB, out FitsInDispenserComponent? fitsB) ||
            !_solution.TryGetSolution(beakerA, fitsA.Solution, out var solutionEntityA, out var solutionA) ||
            !_solution.TryGetSolution(beakerB, fitsB.Solution, out var solutionEntityB, out var solutionB) ||
            solutionA.Volume == 0 ||
            solutionB.Volume == 0)
        {
            return;
        }

        // Same mixing as a chemical payload: pour B into A, then react the result.
        solutionA.MaxVolume += solutionB.MaxVolume;
        _solution.TryAddSolution(solutionEntityA.Value, solutionB);
        _solution.RemoveAllSolution(solutionEntityB.Value);
        _solution.UpdateChemicals(solutionEntityA.Value);
        solutionA.MaxVolume -= solutionB.MaxVolume;

        // A reaction that ate the whole mixture leaves nothing to release.
        if (solutionA.Volume <= 0)
            return;

        if (!TryGetImpactTile(args.Coordinates, out var tile))
            return;

        // No spread, so the mixture comes apart where it hit.
        SpawnSmoke(shell.Comp.SmokePrototype, tile, solutionA, shell.Comp.PuffDuration, 0);
    }

    protected override void ExplodeShell(EntityUid shell)
    {
        if (!TryComp(shell, out ExplosiveComponent? explosive))
            return;

        _explosion.TriggerExplosive(shell, explosive);
    }
}
