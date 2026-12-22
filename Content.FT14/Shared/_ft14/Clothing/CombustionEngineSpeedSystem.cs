// #Cythisiax Added - the combustion engine's speed modifier. The fork's CombustionEngineSystem poked
// ClothingSpeedModifierSystem.SetSpeedModifier, which Wizden doesn't have (and ClothingSpeedModifierComponent is
// [Access]-locked), so the engine now relays its own modifier through the inventory like any other clothing.
using Content.Shared.Inventory;
using Content.Shared.Movement.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Clothing;

public sealed partial class CombustionEngineSpeedSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CombustionEngineComponent, InventoryRelayedEvent<RefreshMovementSpeedModifiersEvent>>(OnRefreshMoveSpeed);
        SubscribeLocalEvent<CombustionEngineComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnRefreshMoveSpeed(Entity<CombustionEngineComponent> ent, ref InventoryRelayedEvent<RefreshMovementSpeedModifiersEvent> args)
    {
        var modifier = ent.Comp.EngineRunning ? ent.Comp.RunningSpeedModifier : ent.Comp.IdleSpeedModifier;
        args.Args.ModifySpeed(modifier, modifier);
    }

    // The client learns about the engine switching on or off through the networked state; refresh the wearer then.
    private void OnHandleState(Entity<CombustionEngineComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_container.TryGetContainingContainer((ent.Owner, null, null), out var container))
            _movementSpeed.RefreshMovementSpeedModifiers(container.Owner);
    }

    /// <summary>
    /// Recompute the wearer's speed after the engine switched on or off.
    /// </summary>
    public void RefreshWearer(EntityUid? wearer)
    {
        if (wearer is { } uid)
            _movementSpeed.RefreshMovementSpeedModifiers(uid);
    }
}
