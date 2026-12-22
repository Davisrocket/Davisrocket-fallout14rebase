// #Cythisiax Added - the bits of GET 'ARD that both the server and the player's own screen need, the slow walk and not falling over
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Stunnable;

namespace Content.Shared._ft14.SuperMutant;

public sealed partial class SharedMutantAbilitiesSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MutantBraceComponent, ComponentStartup>(OnBraceChanged);
        SubscribeLocalEvent<MutantBraceComponent, ComponentShutdown>(OnBraceRemoved);
        SubscribeLocalEvent<MutantBraceComponent, RefreshMovementSpeedModifiersEvent>(OnBraceRefreshSpeed);
        SubscribeLocalEvent<MutantBraceComponent, KnockDownAttemptEvent>(OnBraceKnockDownAttempt);
    }

    private void OnBraceChanged(Entity<MutantBraceComponent> ent, ref ComponentStartup args)
    {
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnBraceRemoved(Entity<MutantBraceComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnBraceRefreshSpeed(Entity<MutantBraceComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        // while the stance is being taken off the component is still there, skip so the slow goes away
        if (ent.Comp.LifeStage >= ComponentLifeStage.Stopping)
            return;

        // half walking speed, and sprinting just gives you that same slow walk
        var walk = ent.Comp.WalkFactor;
        var sprint = walk;
        if (TryComp<MovementSpeedModifierComponent>(ent.Owner, out var move) && move.BaseSprintSpeed > 0f)
            sprint = walk * move.BaseWalkSpeed / move.BaseSprintSpeed;

        args.ModifySpeed(walk, sprint); // #Cythisiax Edited - Wizden has no speed-modifier immunity to bypass
    }

    // #Cythisiax Edited - Wizden knockdown: the fork's BeforeKnockdownEvent.Shrugged and KnockedDown status removal
    // become a cancelled KnockDownAttemptEvent. They plant their feet so they never fall or drop what they hold;
    // any stun that came with the hit still lands, since stuns are a separate status effect.
    private void OnBraceKnockDownAttempt(Entity<MutantBraceComponent> ent, ref KnockDownAttemptEvent args)
    {
        args.Cancelled = true;
    }
}
