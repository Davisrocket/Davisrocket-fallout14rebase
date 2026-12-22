using Content.Server.Explosion.EntitySystems;
using Content.Shared._ft14.Support;
using Content.Shared.Light.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using Content.Shared.Light.EntitySystems;

namespace Content.Server._ft14.Support
{

    /// <summary>
    /// Handles simple timed artillery strikes.
    /// </summary>
    public sealed partial class ArtilleryStrikeSystem : SharedArtilleryStrikeSystem
    {
        [Dependency] private ExplosionSystem _explosions = default!;
        [Dependency] private IGameTiming _timing = default!;
        [Dependency] private SharedTransformSystem _transform = default!;
        [Dependency] private SharedRoofSystem _roof = default!;
        [Dependency] private SharedMapSystem _mapSystem = default!;

        public override void Initialize()
        {
            base.Initialize();
            SubscribeLocalEvent<ArtilleryStrikeComponent, ComponentStartup>(OnStartup);
        }

        private void OnStartup(EntityUid uid, ArtilleryStrikeComponent component, ComponentStartup args)
        {
            component.StartTime = TimeSpan.Zero;
        }


        public override void Update(float frameTime)
        {

            var now = _timing.CurTime;
            var query = EntityQueryEnumerator<ArtilleryStrikeComponent>();
            while (query.MoveNext(out var uid, out var comp))
            {
                // #Cythisiax Edited - ExpendableLight moved to Content.Shared, Activated is a shared state check
                if (TryComp<ExpendableLightComponent>(uid, out var light))
                {
                    if (!light.Activated)
                        continue;

                    if (comp.StartTime == TimeSpan.Zero)
                        comp.StartTime = now;
                }
                else if (comp.StartTime == TimeSpan.Zero)
                {
                    comp.StartTime = now;
                }

                if (now < comp.StartTime + comp.Delay)
                    continue;

                if (comp.Target.MapId == MapId.Nullspace)
                    comp.Target = _transform.GetMapCoordinates(uid);

                if (_mapSystem.TryFindGridAt(comp.Target, out var gridUid, out var grid))
                {
                    var tile = _mapSystem.WorldToTile(gridUid, grid, comp.Target.Position);
                    RoofComponent? roof = null;
                    if (Resolve(gridUid, ref roof, false))
                    {
                        var gridEnt = (gridUid, grid, roof);
                        if (_roof.IsRooved(gridEnt, tile))
                        {
                            QueueDel(uid);
                            continue;
                        }
                    }
                }

                // #Cythisiax Edited - Wizden QueueExplosion takes the cause before tileBreakScale
                _explosions.QueueExplosion(
                    comp.Target,
                    comp.ExplosionType,
                    comp.Intensity,
                    comp.Slope,
                    comp.MaxIntensity,
                    null,
                    comp.TileBreakScale,
                    canCreateVacuum: false);
                QueueDel(uid);
            }
        }

        public EntityUid ScheduleStrike(
            MapCoordinates target,
            TimeSpan delay,
            string type = "Default",
            float intensity = 50f,
            float slope = 3f,
            float maxIntensity = 10f,
            float tileBreakScale = 1f
        )
        {
            var ent = Spawn(null, target);
            var comp = EnsureComp<ArtilleryStrikeComponent>(ent);
            comp.Target = MapCoordinates.Nullspace;
            comp.Delay = delay;
            comp.ExplosionType = type;
            comp.Intensity = intensity;
            comp.Slope = slope;
            comp.MaxIntensity = maxIntensity;
            comp.TileBreakScale = tileBreakScale;
            // StartTime will be initialized when the flare activates.
            comp.StartTime = TimeSpan.Zero;
            Dirty(ent, comp);
            return ent;
        }
    }
}
