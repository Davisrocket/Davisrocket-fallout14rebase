using Content.Server.Decals;
using Content.Shared.Decals;
using Content.Shared.Light.Components;
using Content.Shared._ft14.Weather;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Weather;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Cleanup;

/// <summary>
/// Raised directed on a decal spawner entity for every decal it adds.
/// #Cythisiax Added - Wizden's RandomDecalSpawnerSystem discards the decal index, so the spawner raises this after TryAddDecal
/// (the one-line hook is in needs-15b.md). Without the hook nothing is tracked and blood decals simply never expire.
/// </summary>
[ByRefEvent]
public readonly record struct RandomDecalSpawnedEvent(
    EntityUid GridUid,
    DecalIndex DecalId,
    EntityCoordinates Coordinates,
    Color Color);

/// <summary>
/// Removes generated gore decals after a bounded lifetime. Grid decals are map data rather than
/// entities, so they cannot use <c>TimedDespawnComponent</c>. The tracker updates only opted-in
/// blood spawners and fades in ten-second steps to avoid per-frame decal/network churn.
/// </summary>
public sealed partial class MisfitsBloodDecalLifetimeSystem : EntitySystem
{
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(10);

    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedWeatherSystem _weather = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!; // #Cythisiax Added - rain is a status effect on the map now
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<(EntityUid GridUid, DecalIndex DecalId), TrackedDecal> _tracked = new();
    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MisfitsBloodDecalLifetimeComponent, RandomDecalSpawnedEvent>(OnDecalSpawned);
    }

    private void OnDecalSpawned(Entity<MisfitsBloodDecalLifetimeComponent> ent, ref RandomDecalSpawnedEvent args)
    {
        var lifetime = TimeSpan.FromSeconds(Math.Max(0f, ent.Comp.Lifetime));
        if (lifetime <= TimeSpan.Zero)
            return;

        var fadeDuration = TimeSpan.FromSeconds(Math.Clamp(ent.Comp.FadeDuration, 0f, ent.Comp.Lifetime));
        var now = _timing.CurTime;
        _tracked[(args.GridUid, args.DecalId)] = new TrackedDecal(
            args.Coordinates,
            args.Color,
            now + lifetime - fadeDuration,
            now + lifetime,
            TimeSpan.FromSeconds(Math.Max(0f, ent.Comp.RainFadeDuration)));
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;
        var remove = new List<(EntityUid GridUid, DecalIndex DecalId)>();

        foreach (var (key, decal) in _tracked)
        {
            // Grids can be deleted before their tracked decals expire. Passing a
            // deleted grid into DecalSystem causes a resolve error every update.
            if (!HasComp<DecalGridComponent>(key.GridUid))
            {
                remove.Add(key);
                continue;
            }

            if (IsExposedToRain(key.GridUid, decal.Coordinates) && decal.RainFadeDuration > TimeSpan.Zero)
            {
                var rainExpiry = now + decal.RainFadeDuration;
                if (rainExpiry < decal.ExpiresAt)
                {
                    decal.FadeStart = now;
                    decal.ExpiresAt = rainExpiry;
                }
            }

            if (now >= decal.ExpiresAt)
            {
                _decals.RemoveDecal(key.GridUid, key.DecalId);
                remove.Add(key);
                continue;
            }

            if (now < decal.FadeStart)
                continue;

            var duration = decal.ExpiresAt - decal.FadeStart;
            var alpha = duration <= TimeSpan.Zero
                ? 0f
                : Math.Clamp((float) ((decal.ExpiresAt - now) / duration), 0f, 1f);

            // A false result means a janitor, cleaner, map deletion, or another system already removed it.
            if (!_decals.SetDecalColor(
                    key.GridUid,
                    key.DecalId,
                    decal.Color.WithAlpha(decal.Color.A * alpha)))
                remove.Add(key);
        }

        foreach (var key in remove)
            _tracked.Remove(key);
    }

    private bool IsExposedToRain(EntityUid gridUid, EntityCoordinates coordinates)
    {
        if (!TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var mapUid = Transform(gridUid).MapUid;
        if (mapUid == null)
            return false;

        // #Cythisiax Edited - Wizden weather is a status effect on the map entity; any effect with a rainfall look washes blood
        if (!_statusEffects.TryEffectsWithComp<RainfallLookComponent>(mapUid, out var effects))
            return false;

        var raining = false;
        foreach (var effect in effects)
        {
            if (_weather.GetWeatherPercent(new Entity<StatusEffectComponent>(effect.Owner, effect.Comp2)) > 0f)
            {
                raining = true;
                break;
            }
        }

        if (!raining)
            return false;

        TryComp<RoofComponent>(gridUid, out var roof);
        var tile = _map.GetTileRef(gridUid, grid, coordinates);
        return _weather.CanWeatherAffect(new Entity<MapGridComponent?, RoofComponent?>(gridUid, grid, roof), tile);
    }

    private sealed class TrackedDecal(
        EntityCoordinates coordinates,
        Color color,
        TimeSpan fadeStart,
        TimeSpan expiresAt,
        TimeSpan rainFadeDuration)
    {
        public EntityCoordinates Coordinates { get; } = coordinates;
        public Color Color { get; } = color;
        public TimeSpan FadeStart { get; set; } = fadeStart;
        public TimeSpan ExpiresAt { get; set; } = expiresAt;
        public TimeSpan RainFadeDuration { get; } = rainFadeDuration;
    }
}
