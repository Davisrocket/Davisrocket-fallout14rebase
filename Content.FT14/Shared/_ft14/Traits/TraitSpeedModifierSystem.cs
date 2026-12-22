// #Cythisiax Added - ported from fork Content.Shared/Traits/Assorted/Systems/TraitSpeedModifierSystem.cs
// Fork's bypassImmunity flag dropped: Wizden ModifySpeed(walk, sprint) has no immunity bypass.
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;

namespace Content.Shared._ft14.Traits;

public sealed partial class TraitSpeedModifierSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TraitSpeedModifierComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<TraitSpeedModifierComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeed);
    }

    private void OnRefreshMovementSpeed(EntityUid uid, TraitSpeedModifierComponent component, RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(component.WalkModifier, component.SprintModifier);
    }

    private void OnStartup(EntityUid uid, TraitSpeedModifierComponent component, ComponentStartup args)
    {
        if (!TryComp<MovementSpeedModifierComponent>(uid, out var move))
            return;

        _movement.RefreshMovementSpeedModifiers((uid, move));
    }
}
