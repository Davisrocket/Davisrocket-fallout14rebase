using Content.Shared._ft14.Vehicles;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Vehicles;

public sealed partial class MotorbikeSystem : SharedMotorbikeSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const double FlashesPerSecond = 5;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        // a burning bike flashes red until it blows up
        var red = (int) (_timing.CurTime.TotalSeconds * FlashesPerSecond) % 2 == 0;
        var query = EntityQueryEnumerator<MotorbikeComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var bike, out var sprite))
        {
            if (bike.Burning)
                _sprite.LayerSetColor((uid, sprite), 0, red ? Color.Red : Color.White);
        }
    }
}
