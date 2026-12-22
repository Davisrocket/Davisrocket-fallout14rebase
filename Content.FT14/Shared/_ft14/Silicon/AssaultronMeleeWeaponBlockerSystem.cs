using Content.Shared.Weapons.Melee;
using Content.Shared.Wieldable;

namespace Content.Shared._ft14.Silicon;

// #Cythisiax Edited - Wizden raises WieldAttemptEvent on the user (EE raised BeforeWieldEvent on the item), so the
// blocker listens on the Assaultron itself and lets Wizden show the popup through the event's Message.
public sealed partial class AssaultronMeleeWeaponBlockerSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AssaultronMeleeWeaponBlockerComponent, WieldAttemptEvent>(OnWieldAttempt);
    }

    private void OnWieldAttempt(Entity<AssaultronMeleeWeaponBlockerComponent> ent, ref WieldAttemptEvent args)
    {
        if (args.Cancelled || !HasComp<MeleeWeaponComponent>(args.Wielded))
            return;

        args.Message = ent.Comp.Popup; // plain text in the fork component, not a loc id
        args.Cancel();
    }
}
