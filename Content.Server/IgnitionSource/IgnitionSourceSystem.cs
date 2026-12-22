using Content.Server.Atmos.EntitySystems;
using Content.Shared.IgnitionSource;

namespace Content.Server.IgnitionSource;

public sealed partial class IgnitionSourceSystem : SharedIgnitionSourceSystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    // #Cythisiax Added - the air only reads this heat on its own updates, so pushing it every game tick was wasted
    private float _accumulator;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // #Cythisiax Fixed - the fork's once per air update limit was lost in the port
        _accumulator += frameTime;
        if (_accumulator < _atmosphere.AtmosTime)
            return;
        _accumulator = 0f;

        var query = EntityQueryEnumerator<IgnitionSourceComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (!comp.Ignited)
                continue;

            if (xform.GridUid is { } gridUid)
            {
                var position = _transform.GetGridOrMapTilePosition(uid, xform);
                _atmosphere.HotspotExpose(gridUid, position, comp.Temperature, 50, uid, true);
            }
        }
    }
}
