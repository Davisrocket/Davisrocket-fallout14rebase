// #Cythisiax Added - Shows the pilot's typing bubble on the power armour frame. The pilot's own sprite is hidden in the frame's container.
using System.Numerics;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Chat.TypingIndicator;
using Robust.Client.GameObjects;

namespace Content.Client._ft14.PowerArmor;

/// <summary>
/// Copies the pilot's typing indicator layer onto the frame sprite every frame. The layer exists on the frame only while
/// it shows, so each new bubble is added on top of everything drawn so far.
/// </summary>
public sealed partial class PowerArmorFrameTypingVisualizerSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private const string TypingKey = "pa-typing";

    /// <summary>The bubble is drawn a little left of where it sits on a person, so it stays off the helmet.</summary>
    private static readonly Vector2 HelmetNudge = new(-2f / 32f, 0f);

    /// <summary>Frames that have the bubble now.</summary>
    private readonly HashSet<EntityUid> _drawn = new();

    private readonly HashSet<EntityUid> _current = new();

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        _current.Clear();

        var query = EntityQueryEnumerator<PowerArmorPilotComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var pilot, out var sprite))
        {
            if (pilot.Frame is not { } frame || !TryComp<SpriteComponent>(frame, out var frameSprite))
                continue;

            if (!_sprite.LayerMapTryGet((uid, sprite), TypingIndicatorLayers.Base, out var index, false)
                || !_sprite.TryGetLayer((uid, sprite), index, out var layer, false)
                || !layer.Visible
                || layer.ActualRsi is not { } rsi)
            {
                continue;
            }

            _current.Add(frame);
            _drawn.Add(frame);
            Copy(layer, rsi, (frame, frameSprite));
        }

        // The pilot stopped typing, got out, or is gone.
        _drawn.RemoveWhere(frame =>
        {
            if (_current.Contains(frame))
                return false;

            if (TryComp<SpriteComponent>(frame, out var sprite))
                _sprite.RemoveLayer((frame, sprite), TypingKey, false);

            return true;
        });
    }

    private void Copy(SpriteComponent.Layer from, Robust.Client.Graphics.RSI rsi, Entity<SpriteComponent> frame)
    {
        var index = _sprite.LayerMapReserve(frame.AsNullable(), TypingKey);
        if (!_sprite.TryGetLayer(frame.AsNullable(), index, out var to, false))
            return;

        // Only on a change, so the animation is not restarted.
        if (to.RSI != rsi || to.State != from.State)
            _sprite.LayerSetRsi(frame.AsNullable(), index, rsi, from.State);

        if (to.ShaderPrototype != from.ShaderPrototype)
        {
            if (from.ShaderPrototype is { } shader)
                frame.Comp.LayerSetShader(index, shader.Id);
            else
                frame.Comp.LayerSetShader(index, null, null);
        }

        _sprite.LayerSetVisible(frame.AsNullable(), index, true);
        PowerArmorFrameScale.Apply(_sprite, frame.AsNullable(), index, from.Scale, from.Offset + HelmetNudge);
    }
}
