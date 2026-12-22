// #Cythisiax Added - melee half of the fork's ProstheticLimbSystem. The fork listened to every GetMeleeDamageEvent and
// checked the attacker's hands; Wizden raises that event on the weapon only. So, like OniSystem, a body with a prosthetic
// hand gets a marker (ProstheticWearer), the items it holds get another (HeldByProsthetic), and both subscribe. Bare
// fists swing with the body itself as the weapon.
using Content.Shared._ft14.Prosthetics;
using Content.Shared.Body;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Containers;

namespace Content.Server._ft14.Prosthetics;

/// <summary>
/// Added to a body while it has a prosthetic organ installed.
/// </summary>
[RegisterComponent]
public sealed partial class ProstheticWearerComponent : Component;

/// <summary>
/// Added to an item held by a <see cref="ProstheticWearerComponent"/> body.
/// </summary>
[RegisterComponent]
public sealed partial class HeldByProstheticComponent : Component
{
    [DataField]
    public EntityUid Holder;
}

public sealed partial class ProstheticMeleeSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, OrganInsertedIntoEvent>(OnOrganInserted);
        SubscribeLocalEvent<ProstheticWearerComponent, ComponentStartup>(OnWearerStartup);
        SubscribeLocalEvent<ProstheticWearerComponent, EntInsertedIntoContainerMessage>(OnEntInserted);
        SubscribeLocalEvent<ProstheticWearerComponent, EntRemovedFromContainerMessage>(OnEntRemoved);
        SubscribeLocalEvent<ProstheticWearerComponent, GetMeleeDamageEvent>(OnUnarmedMeleeDamage);
        SubscribeLocalEvent<HeldByProstheticComponent, GetMeleeDamageEvent>(OnHeldMeleeDamage);
    }

    private void OnOrganInserted(Entity<BodyComponent> ent, ref OrganInsertedIntoEvent args)
    {
        if (HasComp<ProstheticLimbComponent>(args.Organ))
            EnsureComp<ProstheticWearerComponent>(ent);
    }

    private void OnWearerStartup(Entity<ProstheticWearerComponent> ent, ref ComponentStartup args)
    {
        // Whatever the character is already holding when the prosthetic goes on.
        foreach (var held in _hands.EnumerateHeld(ent.Owner))
        {
            EnsureComp<HeldByProstheticComponent>(held).Holder = ent.Owner;
        }
    }

    private void OnEntInserted(Entity<ProstheticWearerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!_hands.IsHolding(ent.Owner, args.Entity))
            return;

        EnsureComp<HeldByProstheticComponent>(args.Entity).Holder = ent.Owner;
    }

    private void OnEntRemoved(Entity<ProstheticWearerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (TryComp<HeldByProstheticComponent>(args.Entity, out var held) && held.Holder == ent.Owner)
            RemComp<HeldByProstheticComponent>(args.Entity);
    }

    // The event is raised on the weapon, which is the body itself for bare-handed swings.
    private void OnUnarmedMeleeDamage(Entity<ProstheticWearerComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.User == ent.Owner)
            args.Damage *= GetMeleeModifier(ent.Owner);
    }

    private void OnHeldMeleeDamage(Entity<HeldByProstheticComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.User == ent.Comp.Holder)
            args.Damage *= GetMeleeModifier(args.User);
    }

    private float GetMeleeModifier(EntityUid body)
    {
        var modifier = 1f;
        foreach (var organ in _body.EnumerateOrgans<ProstheticLimbComponent>(body))
        {
            modifier *= organ.Comp2.MeleeDamageModifier;
        }

        return modifier;
    }
}
