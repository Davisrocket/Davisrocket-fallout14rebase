// #Cythisiax Added - the fork's default slowdown while a gun or melee weapon is wielded.
using Content.Shared._ft14.Nightkin;
using Content.Shared.Hands;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Wieldable.Components;

namespace Content.Shared.Wieldable;

public abstract partial class SharedWieldableSystem
{
    private const float F14WieldedSpeedModifier = 0.85f;

    private void InitializeF14WieldSlowdown()
    {
        SubscribeLocalEvent<WieldableComponent, ItemWieldedEvent>(OnF14Wielded);
        SubscribeLocalEvent<WieldableComponent, HeldRelayedEvent<RefreshMovementSpeedModifiersEvent>>(OnF14RefreshSpeed);
    }

    private void OnF14Wielded(Entity<WieldableComponent> ent, ref ItemWieldedEvent args)
    {
        _movementSpeedModifier.RefreshMovementSpeedModifiers(args.User);
    }

    private void OnF14RefreshSpeed(Entity<WieldableComponent> ent, ref HeldRelayedEvent<RefreshMovementSpeedModifiersEvent> args)
    {
        // A weapon with its own SpeedModifiedOnWield uses that value instead of the default.
        if (!ent.Comp.Wielded || HasComp<SpeedModifiedOnWieldComponent>(ent.Owner))
            return;

        if (!HasComp<MeleeWeaponComponent>(ent.Owner) && !HasComp<GunComponent>(ent.Owner))
            return;

        if (F14IgnoresWieldSlowdown(ent.Owner))
            return;

        args.Args.ModifySpeed(F14WieldedSpeedModifier);
    }

    private bool F14IgnoresWieldSlowdown(EntityUid weapon)
    {
        var holder = Transform(weapon).ParentUid;

        // Super mutants and nightkin carry melee-capable weapons without slowing down.
        if (HasComp<MeleeWeaponComponent>(weapon) &&
            TryComp<HumanoidProfileComponent>(holder, out var humanoid) &&
            (humanoid.Species.Id == "SuperMutant" || humanoid.Species.Id == "Nightkin"))
            return true;

        // Gun handling modifier holders (player nightkin) don't slow down with guns.
        return HasComp<GunComponent>(weapon) && HasComp<GunHandlingModifierComponent>(holder);
    }
}
