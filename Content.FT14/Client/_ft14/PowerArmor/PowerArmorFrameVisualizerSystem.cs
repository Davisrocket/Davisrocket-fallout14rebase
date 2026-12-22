// #Cythisiax Added - Builds the power armour frame sprite from the fitted parts.
using System.Numerics;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Containers;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._ft14.PowerArmor;

/// <summary>
/// Draws each fitted part as a sprite layer on the frame. The frame layer itself is also
/// <c>MechVisualLayers.Base</c>, so Wizden's ClientMechSystem keeps driving its state.
/// The pilot's held items are drawn by PowerArmorFrameHandsVisualizerSystem.
/// This system subscribes no frame events: the shared frame system owns those, and calls our static hooks instead.
/// </summary>
public sealed partial class PowerArmorFrameVisualizerSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly Color BrokenColor = new(0.35f, 0.35f, 0.35f, 1f);

    public override void Initialize()
    {
        SubscribeLocalEvent<PowerArmorPartComponent, AfterAutoHandleStateEvent>(OnPartState);
        SubscribeLocalEvent<ContainerFillComponent, ComponentStartup>(OnFillStartup);

        PowerArmorFrameClientHooks.PartsChanged = RefreshFrame;
        PowerArmorFrameClientHooks.PilotChanged = RefreshFrame;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        PowerArmorFrameClientHooks.PartsChanged = null;
        PowerArmorFrameClientHooks.PilotChanged = null;
    }

    private void OnPartState(Entity<PowerArmorPartComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Comp.Frame is { } frame)
            RefreshFrame(frame);
    }

    private void OnFillStartup(Entity<ContainerFillComponent> ent, ref ComponentStartup args)
    {
        if (IsClientSide(ent.Owner) && HasComp<PowerArmorFrameComponent>(ent))
            RefreshFrame(ent);
    }

    /// <summary>
    /// The part a UI icon (loadout sheet, spawn menu) should show in a slot. Icons are client-only entities whose
    /// containers are never filled, so the part is read from what the preset would be filled with.
    /// </summary>
    private PowerArmorPartComponent? GetPreviewPart(EntityUid frame, string containerId)
    {
        if (!IsClientSide(frame)
            || !TryComp<ContainerFillComponent>(frame, out var fill)
            || !fill.Containers.TryGetValue(containerId, out var ids))
        {
            return null;
        }

        foreach (var id in ids)
        {
            if (_prototype.TryIndex(id, out var proto)
                && proto.TryComp<PowerArmorPartComponent>(out var part, Factory))
            {
                return part;
            }
        }

        return null;
    }

    private static PowerArmorFrameVisualLayers LayerFor(PowerArmorPartSlot slot)
    {
        return slot switch
        {
            PowerArmorPartSlot.Helmet => PowerArmorFrameVisualLayers.Helmet,
            PowerArmorPartSlot.Torso => PowerArmorFrameVisualLayers.Torso,
            PowerArmorPartSlot.LeftArm => PowerArmorFrameVisualLayers.ArmLeft,
            PowerArmorPartSlot.RightArm => PowerArmorFrameVisualLayers.ArmRight,
            PowerArmorPartSlot.LeftLeg => PowerArmorFrameVisualLayers.LegLeft,
            _ => PowerArmorFrameVisualLayers.LegRight,
        };
    }

    /// <summary>The bare frame region a fitted part covers. The helmet covers none: the frame sprite has no head.</summary>
    private static PowerArmorFrameVisualLayers? FrameRegionFor(PowerArmorPartSlot slot)
    {
        return slot switch
        {
            PowerArmorPartSlot.Torso => PowerArmorFrameVisualLayers.Frame,
            PowerArmorPartSlot.LeftArm => PowerArmorFrameVisualLayers.FrameArmLeft,
            PowerArmorPartSlot.RightArm => PowerArmorFrameVisualLayers.FrameArmRight,
            PowerArmorPartSlot.LeftLeg => PowerArmorFrameVisualLayers.FrameLegLeft,
            PowerArmorPartSlot.RightLeg => PowerArmorFrameVisualLayers.FrameLegRight,
            _ => null,
        };
    }

    private void RefreshFrame(EntityUid frame)
    {
        if (!TryComp<SpriteComponent>(frame, out var spriteComp))
            return;

        Entity<SpriteComponent?> sprite = (frame, spriteComp);

        foreach (var slot in PowerArmorFrameComponent.AllSlots)
        {
            var layer = LayerFor(slot);
            if (!_sprite.LayerMapTryGet(sprite, layer, out var index, false))
                continue;

            PowerArmorPartComponent? part = null;
            if (_container.TryGetContainer(frame, PowerArmorFrameComponent.ContainerId(slot), out var container))
            {
                foreach (var contained in container.ContainedEntities)
                {
                    if (TryComp(contained, out part))
                        break;
                }
            }

            part ??= GetPreviewPart(frame, PowerArmorFrameComponent.ContainerId(slot));

            // A fitted part hides the bare frame under it, broken or not, so the frame never shows around a part.
            if (FrameRegionFor(slot) is { } region && _sprite.LayerExists(sprite, region))
                _sprite.LayerSetVisible(sprite, region, part == null);

            if (part == null || part.WornRsi is not { } rsi || part.WornState == null)
            {
                _sprite.LayerSetVisible(sprite, layer, false);
                continue;
            }

            _sprite.LayerSetRsi(sprite, layer, rsi, part.WornState);
            _sprite.LayerSetColor(sprite, layer, part.Broken ? BrokenColor : Color.White);
            PowerArmorFrameScale.Apply(_sprite, sprite, index, Vector2.One, Vector2.Zero);
            _sprite.LayerSetVisible(sprite, layer, true);
        }
    }
}
