// #Cythisiax Added - ported from fork Content.Shared/Clothing/EntitySystems/EmitsSoundOnMoveSystem.cs
// #Cythisiax Edited - Wizden IsWeightless takes only the entity (no physics/xform overload); the fork's physics arg is dropped.
using Content.Shared._ft14.Traits;
using Content.Shared.Clothing.Components;
using Content.Shared.Gravity;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Movement.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Clothing;

public sealed partial class EmitsSoundOnMoveSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private IGameTiming _timing = default!;

    private EntityQuery<InputMoverComponent> _moverQuery;
    private EntityQuery<ClothingComponent> _clothingQuery;
    private EntityQuery<FootstepVolumeModifierComponent> _footstepVolumeQuery;

    public override void Initialize()
    {
        base.Initialize();

        _moverQuery = GetEntityQuery<InputMoverComponent>();
        _clothingQuery = GetEntityQuery<ClothingComponent>();
        _footstepVolumeQuery = GetEntityQuery<FootstepVolumeModifierComponent>();

        SubscribeLocalEvent<EmitsSoundOnMoveComponent, GotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<EmitsSoundOnMoveComponent, GotUnequippedEvent>(OnUnequipped);
    }

    private void OnEquipped(EntityUid uid, EmitsSoundOnMoveComponent component, GotEquippedEvent args)
    {
        component.IsSlotValid = !args.SlotFlags.HasFlag(SlotFlags.POCKET);
    }

    private void OnUnequipped(EntityUid uid, EmitsSoundOnMoveComponent component, GotUnequippedEvent args)
    {
        component.IsSlotValid = true;
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<EmitsSoundOnMoveComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            UpdateSound(uid, comp);
        }
    }

    private void UpdateSound(EntityUid uid, EmitsSoundOnMoveComponent component)
    {
        if (!_timing.IsFirstTimePredicted)
            return;

        var xform = Transform(uid);

        // Space does not transmit sound
        if (xform.GridUid == null)
            return;

        if (component.RequiresGravity && _gravity.IsWeightless(uid))
            return;

        var parent = xform.ParentUid;

        var isWorn = parent is { Valid: true } &&
                     _clothingQuery.TryGetComponent(uid, out var clothing)
                     && clothing.InSlot != null
                     && component.IsSlotValid;

        if (component.RequiresWorn && !isWorn)
            return;

        // If this entity is worn by another entity, use that entity's coordinates
        var coordinates = isWorn ? Transform(parent).Coordinates : xform.Coordinates;
        var distanceNeeded = (isWorn && _moverQuery.TryGetComponent(parent, out var mover) && mover.Sprinting)
            ? component.DistanceWalking // The parent is a mob that is currently sprinting
            : component.DistanceSprinting; // The parent is not a mob or is not sprinting

        if (!coordinates.TryDistance(EntityManager, component.LastPosition, out var distance) || distance > distanceNeeded)
            component.SoundDistance = distanceNeeded;
        else
            component.SoundDistance += distance;

        component.LastPosition = coordinates;
        if (component.SoundDistance < distanceNeeded)
            return;
        component.SoundDistance -= distanceNeeded;

        var sound = component.SoundCollection;
        var volume = sound.Params.Volume;

        // Only ClothVolumeModifier applies here; the walk/sprint modifiers do not.
        if (isWorn && _footstepVolumeQuery.TryGetComponent(parent, out var footstepVolume))
            volume += footstepVolume.ClothVolumeModifier;

        var audioParams = sound.Params
            .WithVolume(volume)
            .WithVariation(sound.Params.Variation ?? 0f);

        _audio.PlayPredicted(sound, uid, uid, audioParams);
    }
}
