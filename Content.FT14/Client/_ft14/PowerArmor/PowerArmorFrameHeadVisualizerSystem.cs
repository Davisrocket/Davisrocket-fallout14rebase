// #Cythisiax Added - Draws the pilot's head on a power armour frame with no helmet. The pilot's own sprite is hidden in the frame's container.
using System.Linq;
using Content.Client.Inventory;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Client._ft14.PowerArmor;

/// <summary>
/// Copies the pilot's head, hair and headwear layers onto the frame sprite. Many systems change those layers
/// (blinking, markings, hats, masks), so a cheap compare a few times a second finds changes rather than events.
/// </summary>
public sealed partial class PowerArmorFrameHeadVisualizerSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MarkingManager _marking = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(0.1);

    private static readonly HumanoidVisualLayers[] HeadLayers =
    {
        HumanoidVisualLayers.Head,
        HumanoidVisualLayers.Snout,
        HumanoidVisualLayers.SnoutCover,
        HumanoidVisualLayers.Eyes,
        HumanoidVisualLayers.Eyelids,
        HumanoidVisualLayers.OverEyes,
        HumanoidVisualLayers.FacialHair,
        HumanoidVisualLayers.Hair,
        HumanoidVisualLayers.HeadSide,
        HumanoidVisualLayers.HeadTop,
    };

    /// <summary>Inventory slots worn on the head.</summary>
    private static readonly string[] HeadSlots = { "ears", "eyes", "mask", "head" };

    private const string SuitLayer = "outerClothing";

    /// <summary>What this system drew on each frame.</summary>
    private readonly Dictionary<EntityUid, (int Hash, List<object> Keys)> _drawn = new();

    private readonly List<(int Index, object Key, SpriteComponent.Layer Layer)> _found = new();
    private readonly HashSet<object> _seen = new();
    private TimeSpan _next;

    public override void Initialize()
    {
        base.Initialize();

        // PowerArmorFrameHandsVisualizerSystem already takes the pilot's own ComponentShutdown.
        SubscribeLocalEvent<PowerArmorFrameComponent, EntityTerminatingEvent>(OnFrameTerminating);
    }

    private void OnFrameTerminating(Entity<PowerArmorFrameComponent> ent, ref EntityTerminatingEvent args)
    {
        _drawn.Remove(ent);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_timing.RealTime < _next)
            return;

        _next = _timing.RealTime + Interval;

        var current = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<PowerArmorPilotComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var pilot, out var sprite))
        {
            if (pilot.Frame is not { } frame || !TryComp<SpriteComponent>(frame, out var frameSprite))
                continue;

            current.Add(frame);
            Refresh((uid, sprite), (frame, frameSprite));
        }

        // The pilot got out, or is gone.
        foreach (var frame in _drawn.Keys.Where(f => !current.Contains(f)).ToArray())
        {
            Clear(frame);
            _drawn.Remove(frame);
        }
    }

    private void Clear(EntityUid frame)
    {
        if (!_drawn.TryGetValue(frame, out var drawn) || !TryComp<SpriteComponent>(frame, out var sprite))
            return;

        foreach (var key in drawn.Keys)
        {
            if (key is Enum enumKey)
                _sprite.RemoveLayer((frame, sprite), enumKey, false);
            else if (key is string stringKey)
                _sprite.RemoveLayer((frame, sprite), stringKey, false);
        }
    }

    private void Refresh(Entity<SpriteComponent> pilot, Entity<SpriteComponent> frame)
    {
        _found.Clear();
        _seen.Clear();

        // A helmet covers the whole head, so hair and hats do not stick out of it.
        if (!HasHelmet(frame))
            FindHeadLayers(pilot);

        _found.Sort((a, b) => a.Index.CompareTo(b.Index));

        var hash = new HashCode();
        foreach (var (index, key, layer) in _found)
        {
            hash.Add(index);
            hash.Add(key);
            hash.Add(layer.ActualRsi);
            hash.Add(layer.State);
            hash.Add(layer.Texture);
            hash.Add(layer.Color);
            hash.Add(layer.Offset);
            hash.Add(layer.Scale);
            hash.Add(layer.ShaderPrototype);
        }

        var newHash = hash.ToHashCode();
        if (_drawn.TryGetValue(frame, out var old) && old.Hash == newHash)
            return;

        Clear(frame);

        // Same order as on a mob in a suit: the face goes under the armour, hair and headwear go over it.
        var suitIndex = _sprite.LayerMapTryGet(pilot.AsNullable(), SuitLayer, out var suit, false) ? suit : -1;
        var keys = new List<object>();
        var under = 0;

        foreach (var (index, key, layer) in _found)
        {
            int target;
            if (index < suitIndex)
                target = under++;
            else if (!_sprite.LayerMapTryGet(frame.AsNullable(), PowerArmorFrameVisualLayers.Helmet, out target, false))
                target = frame.Comp.AllLayers.Count();

#pragma warning disable CS0612, CS0618 // The engine has no other public way to copy a single layer whole.
            var copy = new SpriteComponent.Layer(layer, frame.Comp);
#pragma warning restore CS0612, CS0618
            _sprite.AddLayer(frame.AsNullable(), copy, target);

            // A layer without an RSI of its own would fall back to the frame's.
            if (layer.RSI == null && layer.Texture == null && layer.ActualRsi is { } rsi)
                _sprite.LayerSetRsi(frame.AsNullable(), target, rsi, layer.State);

            PowerArmorFrameScale.Apply(_sprite, frame.AsNullable(), target, layer.Scale, layer.Offset);

            // The pilot's own keys are kept, because displacement map layers look up the layer they bend by key.
            if (key is Enum enumKey)
                _sprite.LayerMapSet(frame.AsNullable(), enumKey, target);
            else
                _sprite.LayerMapSet(frame.AsNullable(), (string) key, target);

            keys.Add(key);
        }

        _drawn[frame] = (newHash, keys);
    }

    private bool HasHelmet(EntityUid frame)
    {
        return _container.TryGetContainer(frame, PowerArmorFrameComponent.ContainerId(PowerArmorPartSlot.Helmet), out var container)
               && container.ContainedEntities.Count > 0;
    }

    private void FindHeadLayers(Entity<SpriteComponent> pilot)
    {
        foreach (var layer in HeadLayers)
        {
            AddFound(pilot, layer);
        }

        // Hair, beards, horns and so on are markings, each with layers of its own.
        foreach (var organ in _body.EnumerateOrgans<VisualOrganMarkingsComponent>(pilot.Owner))
        {
            foreach (var marking in organ.Comp2.AppliedMarkings)
            {
                if (!_marking.TryGetMarking(marking, out var proto) || !HeadLayers.Contains(proto.BodyPart))
                    continue;

                foreach (var data in proto.Sprites)
                {
                    AddFound(pilot, data.GetLayerID(proto.ID));
                }
            }
        }

        if (!TryComp<InventorySlotsComponent>(pilot, out var slots))
            return;

        foreach (var slot in HeadSlots)
        {
            if (!slots.VisualLayerKeys.TryGetValue(slot, out var layerKeys))
                continue;

            foreach (var key in layerKeys)
            {
                AddFound(pilot, key);
            }
        }
    }

    private void AddFound(Entity<SpriteComponent> pilot, object key)
    {
        if (!_seen.Add(key))
            return;

        int index;
        var found = key is Enum enumKey
            ? _sprite.LayerMapTryGet(pilot.AsNullable(), enumKey, out index, false)
            : _sprite.LayerMapTryGet(pilot.AsNullable(), (string) key, out index, false);

        if (!found
            || !_sprite.TryGetLayer(pilot.AsNullable(), index, out var layer, false)
            || !layer.Visible
            || layer.Blank)
        {
            return;
        }

        _found.Add((index, key, layer));

        // DisplacementMapSystem's key for the map that bends this layer.
        AddFound(pilot, $"{key}-displacement");
    }
}
