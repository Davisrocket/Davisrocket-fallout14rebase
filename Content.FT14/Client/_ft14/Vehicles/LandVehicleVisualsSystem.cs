using Content.Shared._ft14.Vehicles;
using Content.Shared.Vehicle.Components;
using Robust.Client.GameObjects;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._ft14.Vehicles;

/// <summary>
/// Animates a land vehicle while its engine runs, and sorts it under or over whoever rides it.
/// </summary>
public sealed partial class LandVehicleVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var query = EntityQueryEnumerator<LandVehicleComponent, VehicleComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var land, out var vehicle, out var sprite))
        {
            if (_sprite.TryGetLayer((uid, sprite), 0, out var layer, false) && layer.AutoAnimated != land.EngineRunning)
                _sprite.LayerSetAutoAnimated(layer, land.EngineRunning);

            if (vehicle.Operator == null)
            {
                if (land.OriginalDrawDepth is { } original)
                {
                    _sprite.SetDrawDepth((uid, sprite), original);
                    land.OriginalDrawDepth = null;
                }

                continue;
            }

            land.OriginalDrawDepth ??= sprite.DrawDepth;

            var depth = land.DrawOverRider ? (int) DrawDepth.OverMobs : (int) DrawDepth.Objects;
            if (sprite.DrawDepth != depth)
                _sprite.SetDrawDepth((uid, sprite), depth);
        }
    }
}
