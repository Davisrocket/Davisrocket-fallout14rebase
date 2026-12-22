// #Cythisiax Added - rider draw order the fork got from its old vehicle component.
using Content.Shared._ft14.Mountable.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._ft14.Mounts;

/// <summary>
///     Draws a ridden mount under its rider, except when it faces the camera and its head belongs in front.
/// </summary>
public sealed partial class MountDrawDepthSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var mounts = EntityQueryEnumerator<MountableComponent, SpriteComponent, TransformComponent>();
        while (mounts.MoveNext(out var uid, out var mountable, out var sprite, out var xform))
        {
            if (!mountable.DrawUnderRider)
                continue;

            if (mountable.Rider == null)
            {
                if (mountable.OriginalDrawDepth is { } original)
                {
                    _sprite.SetDrawDepth((uid, sprite), original);
                    mountable.OriginalDrawDepth = null;
                }

                continue;
            }

            mountable.OriginalDrawDepth ??= sprite.DrawDepth;

            var facing = (_transform.GetWorldRotation(xform) + _eye.CurrentEye.Rotation).GetCardinalDir();
            var depth = facing == Direction.South ? (int) DrawDepth.OverMobs : (int) DrawDepth.Objects;

            if (sprite.DrawDepth != depth)
                _sprite.SetDrawDepth((uid, sprite), depth);
        }
    }
}
