// #Cythisiax Added - ported from fallout14 Content.Server/Nyanotrasen/Abilities/Oni/OniSystem.cs.
// Kept the melee damage modifiers; dropped the prying speed bonus, the 15x gun spread penalty and the stamina
// damage bonus (Oni is not playable on F14, see Species/oni.yml). The super mutant branch lives in
// SharedMutantPhysiologySystem now.
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Containers;

namespace Content.Server._ft14.Oni;

public sealed class OniSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OniComponent, EntInsertedIntoContainerMessage>(OnEntInserted);
        SubscribeLocalEvent<OniComponent, EntRemovedFromContainerMessage>(OnEntRemoved);
        SubscribeLocalEvent<OniComponent, GetMeleeDamageEvent>(OnUnarmedMeleeDamage);
        SubscribeLocalEvent<HeldByOniComponent, GetMeleeDamageEvent>(OnHeldMeleeDamage);
    }

    private void OnEntInserted(Entity<OniComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        var held = EnsureComp<HeldByOniComponent>(args.Entity);
        held.Holder = ent.Owner;
    }

    private void OnEntRemoved(Entity<OniComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (TryComp<HeldByOniComponent>(args.Entity, out var held) && held.Holder == ent.Owner)
            RemComp<HeldByOniComponent>(args.Entity);
    }

    // the event is raised on the weapon, which is the Oni itself for bare-handed swings
    private void OnUnarmedMeleeDamage(Entity<OniComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.User == ent.Owner)
            args.Modifiers.Add(ent.Comp.MeleeModifiers);
    }

    private void OnHeldMeleeDamage(Entity<HeldByOniComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.User == ent.Comp.Holder && TryComp<OniComponent>(args.User, out var oni))
            args.Modifiers.Add(oni.MeleeModifiers);
    }
}
