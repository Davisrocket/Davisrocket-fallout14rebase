// #Misfits Add - Applies penalties from prosthetic hands and feet only while installed.
// #Cythisiax Edited - nubody port. The body is a bag of organs now: movement speed multiplies the modifier of every
// installed prosthetic organ, and the organ inserted/removed events refresh it (the fork watched container messages
// on body parts). The melee half is server side, see Content.Server._ft14.Prosthetics.ProstheticMeleeSystem.
using Content.Shared.Body;
using Content.Shared.Movement.Systems;

namespace Content.Shared._ft14.Prosthetics;

public sealed partial class ProstheticLimbSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeed);
        SubscribeLocalEvent<ProstheticLimbComponent, OrganGotInsertedEvent>(OnProstheticInserted);
        SubscribeLocalEvent<ProstheticLimbComponent, OrganGotRemovedEvent>(OnProstheticRemoved);
    }

    private void OnRefreshMovementSpeed(EntityUid uid, BodyComponent component, RefreshMovementSpeedModifiersEvent args)
    {
        foreach (var organ in _body.EnumerateOrgans<ProstheticLimbComponent>((uid, component)))
        {
            args.ModifySpeed(organ.Comp2.MovementSpeedModifier);
        }
    }

    private void OnProstheticInserted(Entity<ProstheticLimbComponent> ent, ref OrganGotInsertedEvent args)
    {
        _movement.RefreshMovementSpeedModifiers(args.Target);
    }

    private void OnProstheticRemoved(Entity<ProstheticLimbComponent> ent, ref OrganGotRemovedEvent args)
    {
        // The whole body is being deleted: nothing left to refresh.
        if (LifeStage(args.Target) >= EntityLifeStage.Terminating)
            return;

        _movement.RefreshMovementSpeedModifiers(args.Target);
    }
}
