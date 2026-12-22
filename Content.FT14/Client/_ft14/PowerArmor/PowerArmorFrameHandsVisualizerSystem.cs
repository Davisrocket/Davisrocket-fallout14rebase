// #Cythisiax Added - Draws the pilot's held items on the power armour frame. The pilot's own sprite is hidden in the frame's container.
using System.Numerics;
using Content.Client._ft14.Weapons.Ranged;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._ft14.PowerArmor;

/// <summary>
/// Copies the in-hand layers of whatever the pilot holds onto the frame sprite. HandsSystem raises
/// <see cref="HeldVisualsUpdatedEvent"/> every time a held item appears, changes or goes, so that drives the refresh.
/// <see cref="GunSwaySystem"/> turns the held gun toward the mouse on the pilot's sprite, so that pose is copied every frame.
/// </summary>
public sealed partial class PowerArmorFrameHandsVisualizerSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    private const string AimKey = "pa-hand-aim";

    /// <summary>Layers this system added, per frame: the key on the frame and the key of the same layer on the pilot.</summary>
    private readonly Dictionary<EntityUid, Dictionary<string, string>> _layers = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(GunSwaySystem));

        SubscribeLocalEvent<HeldVisualsUpdatedEvent>(OnHeldVisualsUpdated);
        SubscribeLocalEvent<PowerArmorPilotComponent, AfterAutoHandleStateEvent>(OnPilotState);
        SubscribeLocalEvent<PowerArmorPilotComponent, ComponentShutdown>(OnPilotShutdown);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var query = EntityQueryEnumerator<PowerArmorPilotComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var pilot, out var sprite))
        {
            if (pilot.Frame is { } frame && TryComp<SpriteComponent>(frame, out var frameSprite))
                CopyPose((uid, sprite), (frame, frameSprite));
        }
    }

    /// <summary>Gives the held items on the frame the turn, kick and visibility they have on the pilot right now.</summary>
    private void CopyPose(Entity<SpriteComponent?> pilot, Entity<SpriteComponent?> frame)
    {
        if (_layers.TryGetValue(frame, out var keys))
        {
            foreach (var (frameKey, pilotKey) in keys)
            {
                if (_sprite.TryGetLayer(pilot, pilotKey, out var layer, false)
                    && _sprite.LayerMapTryGet(frame, frameKey, out var index, false))
                {
                    CopyLayerPose(layer, frame, index);
                }
            }
        }

        // While aiming, most guns are drawn from their item sprite on one extra layer instead.
        if (!_sprite.LayerMapTryGet(pilot, GunSwaySystem.PoseKey, out var poseIndex, false)
            || !_sprite.TryGetLayer(pilot, poseIndex, out var pose, false)
            || pose.ActualRsi is not { } rsi)
        {
            _sprite.RemoveLayer(frame, AimKey, false);
            return;
        }

        // Aiming up the screen puts the gun behind the body, at the very bottom of the sprite.
        var behind = poseIndex == 0;
        if (_sprite.LayerMapTryGet(frame, AimKey, out var aimIndex, false) && aimIndex == 0 != behind)
            _sprite.RemoveLayer(frame, AimKey, false);

        if (!_sprite.LayerMapTryGet(frame, AimKey, out aimIndex, false))
        {
            aimIndex = _sprite.AddLayer(frame, new PrototypeLayerData(), behind ? 0 : null);
            _sprite.LayerMapSet(frame, AimKey, aimIndex);
        }

        if (!_sprite.TryGetLayer(frame, aimIndex, out var aim, false))
            return;

        if (aim.RSI != rsi || aim.State != pose.State)
            _sprite.LayerSetRsi(frame, aimIndex, rsi, pose.State);

        CopyLayerPose(pose, frame, aimIndex);
    }

    private void CopyLayerPose(SpriteComponent.Layer from, Entity<SpriteComponent?> frame, int index)
    {
        _sprite.LayerSetVisible(frame, index, from.Visible);
        _sprite.LayerSetRotation(frame, index, from.Rotation);
        PowerArmorFrameScale.Apply(_sprite, frame, index, from.Scale, from.Offset);
    }

    private void OnHeldVisualsUpdated(HeldVisualsUpdatedEvent args)
    {
        if (TryComp<PowerArmorPilotComponent>(args.User, out var pilot))
            Refresh((args.User, pilot));
    }

    private void OnPilotState(Entity<PowerArmorPilotComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    private void OnPilotShutdown(Entity<PowerArmorPilotComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Frame is not { } frame)
            return;

        Clear(frame);
        _layers.Remove(frame);
    }

    /// <summary>Removes the layers added earlier. Safe when the frame or its sprite is already gone.</summary>
    private void Clear(EntityUid frame)
    {
        var hasSprite = TryComp<SpriteComponent>(frame, out var sprite);
        if (hasSprite)
            _sprite.RemoveLayer((frame, sprite), AimKey, false);

        if (!_layers.TryGetValue(frame, out var keys))
            return;

        if (hasSprite)
        {
            foreach (var key in keys.Keys)
            {
                _sprite.RemoveLayer((frame, sprite), key);
            }
        }

        keys.Clear();
    }

    private void Refresh(Entity<PowerArmorPilotComponent> pilot)
    {
        if (pilot.Comp.Frame is not { } frame || !TryComp<SpriteComponent>(frame, out var sprite))
            return;

        Clear(frame);
        var keys = _layers.GetOrNew(frame);

        foreach (var handId in _hands.EnumerateHands(pilot.Owner))
        {
            if (!_hands.TryGetHand(pilot.Owner, handId, out var hand) || _hands.GetHeldItem(pilot.Owner, handId) is not { } held)
                continue;

            var ev = new GetInhandVisualsEvent(pilot.Owner, hand.Value.Location);
            RaiseLocalEvent(held, ev);

            foreach (var (key, data) in ev.Layers)
            {
                var layerKey = $"pa-hand-{handId}-{key}";
                if (!keys.TryAdd(layerKey, key))
                    continue;

                var index = _sprite.LayerMapReserve((frame, sprite), layerKey);

                // Without an RSI of its own a layer uses the item's, as in HandsSystem. Always set it here: the frame
                // sprite has a base RSI, which would otherwise be picked instead.
                if (data.RsiPath == null && data.TexturePath == null)
                {
                    if (TryComp<ItemComponent>(held, out var item) && item.RsiPath != null)
                        _sprite.LayerSetRsi((frame, sprite), index, new ResPath(item.RsiPath));
                    else if (TryComp<SpriteComponent>(held, out var heldSprite))
                        _sprite.LayerSetRsi((frame, sprite), index, heldSprite.BaseRSI);
                }

                _sprite.LayerSetData((frame, sprite), index, data);
                PowerArmorFrameScale.Apply(_sprite, (frame, sprite), index, data.Scale ?? Vector2.One, data.Offset ?? Vector2.Zero);
            }
        }
    }
}
