// #Cythisiax Added - jump and spin emotes, ported from fork Content.Client/Emoting/AnimatedEmotesSystem.cs
using System.Numerics;
using Content.Shared._ft14.Emoting;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;
using Robust.Shared.Maths;

namespace Content.Client._ft14.Emoting;

public sealed partial class F14AnimatedEmoteSystem : EntitySystem
{
    [Dependency] private AnimationPlayerSystem _animation = default!;

    private const string JumpKey = "f14-emote-jump";
    private const string SpinKey = "f14-emote-spin";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<F14AnimatedEmoteEvent>(OnEmote);
    }

    private void OnEmote(F14AnimatedEmoteEvent args)
    {
        if (!TryGetEntity(args.Entity, out var uid) || !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        switch (args.Animation)
        {
            case F14EmoteAnimation.Jump:
                if (!_animation.HasRunningAnimation(uid.Value, JumpKey))
                    _animation.Play(uid.Value, GetJump(sprite.Offset), JumpKey);
                break;
            case F14EmoteAnimation.Spin:
                if (!_animation.HasRunningAnimation(uid.Value, SpinKey))
                    _animation.Play(uid.Value, GetSpin(Transform(uid.Value).LocalRotation), SpinKey);
                break;
        }
    }

    private static Animation GetJump(Vector2 start)
    {
        return new Animation
        {
            Length = TimeSpan.FromMilliseconds(250),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Offset),
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(start, 0f),
                        new AnimationTrackProperty.KeyFrame(start + new Vector2(0f, 0.35f), 0.125f),
                        new AnimationTrackProperty.KeyFrame(start, 0.125f),
                    },
                },
            },
        };
    }

    private static Animation GetSpin(Angle start)
    {
        var track = new AnimationTrackComponentProperty
        {
            ComponentType = typeof(TransformComponent),
            Property = nameof(TransformComponent.LocalRotation),
            InterpolationMode = AnimationInterpolationMode.Linear,
        };

        // Two full turns in quarter steps, ending on the facing we started with.
        track.KeyFrames.Add(new AnimationTrackProperty.KeyFrame(start, 0f));
        for (var step = 1; step <= 8; step++)
        {
            var angle = start + Angle.FromDegrees(step % 4 * 90);
            track.KeyFrames.Add(new AnimationTrackProperty.KeyFrame(angle, 0.075f));
        }

        return new Animation
        {
            Length = TimeSpan.FromMilliseconds(600),
            AnimationTracks = { track },
        };
    }
}
