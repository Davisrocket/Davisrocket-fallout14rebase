// #Misfits Add - Server system for Vault-Tec Combat Stim Injector augment.
// Handles activation, melee damage modifier, damage resistance, timer, and toxin penalty.

using Content.Shared._ft14.Augments;
using Content.Shared._ft14.Weapons; // #Cythisiax Added - review 16: melee damage relay
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Augments;

/// <summary>
/// Server-side activation, damage modifiers, and timer management for the combat stim augment.
/// Boosts melee damage and applies damage resistance while active,
/// then deals Poison damage when the buff expires.
/// </summary>
public sealed partial class AugmentCombatStimSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly ProtoId<DamageTypePrototype> PoisonDamage = "Poison";

    public override void Initialize()
    {
        base.Initialize();

        // Action event fires on the implant entity (action container)
        SubscribeLocalEvent<AugmentCombatStimComponent, ActivateCombatStimEvent>(OnActivate);

        // #Cythisiax Edited - Wizden raises GetMeleeDamageEvent directed on the weapon only (never broadcast), so listen on
        // MeleeWeaponComponent and check args.User. Unarmed attacks use the mob itself as the weapon, so they are covered too.
        // #Cythisiax Fixed - review 16: (MeleeWeapon, GetMeleeDamage) is owned by SharedMutantPhysiologySystem (duplicate subscription
        // crashed startup); it relays UserMeleeDamageMultiplierEvent onto the attacker.
        SubscribeLocalEvent<AugmentCombatStimActiveComponent, UserMeleeDamageMultiplierEvent>(OnGetMeleeDamage);

        // Damage resistance (directed on damaged entity)
        SubscribeLocalEvent<AugmentCombatStimActiveComponent, DamageModifyEvent>(OnDamageModify);
    }

    private void OnActivate(Entity<AugmentCombatStimComponent> ent, ref ActivateCombatStimEvent args)
    {
        if (args.Handled)
            return;

        var performer = args.Performer;

        // Can't stack activations
        if (HasComp<AugmentCombatStimActiveComponent>(performer))
            return;

        // Place active marker on the body
        var active = EnsureComp<AugmentCombatStimActiveComponent>(performer);
        active.MeleeDamageMultiplier = ent.Comp.MeleeDamageMultiplier;
        active.DamageResistanceSet = ent.Comp.DamageResistanceSet;
        active.ToxinDamageOnExpiry = ent.Comp.ToxinDamageOnExpiry;
        active.ExpiresAt = _timing.CurTime + ent.Comp.Duration;
        Dirty(performer, active);

        _audio.PlayPvs(ent.Comp.ActivateSound, performer);
        _popup.PopupEntity(Loc.GetString("augment-combat-stim-activate"), performer, performer);

        args.Handled = true;
    }

    private void OnGetMeleeDamage(Entity<AugmentCombatStimActiveComponent> ent, ref UserMeleeDamageMultiplierEvent args) // #Cythisiax Fixed - review 16: relay
    {
        var comp = ent.Comp;

        // Guard: don't apply if expired (edge case during removal frame)
        if (comp.ExpiresAt != TimeSpan.Zero && comp.ExpiresAt <= _timing.CurTime)
            return;

        args.Multiplier *= comp.MeleeDamageMultiplier; // #Cythisiax Fixed - review 16: relay multiplier
    }

    private void OnDamageModify(Entity<AugmentCombatStimActiveComponent> ent, ref DamageModifyEvent args)
    {
        // Guard: don't apply if expired
        if (ent.Comp.ExpiresAt != TimeSpan.Zero && ent.Comp.ExpiresAt <= _timing.CurTime)
            return;

        if (!_proto.TryIndex(ent.Comp.DamageResistanceSet, out var modifierSet))
            return;

        // Apply damage resistance coefficients
        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, modifierSet);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<AugmentCombatStimActiveComponent>();

        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.ExpiresAt > now)
                continue;

            var toxinDamage = comp.ToxinDamageOnExpiry;

            // Buff expired — remove marker
            RemComp<AugmentCombatStimActiveComponent>(uid);

            // Toxin penalty: deal Poison damage as the crash
            var damage = new DamageSpecifier();
            damage.DamageDict.Add(PoisonDamage, FixedPoint2.New(toxinDamage));
            _damageable.TryChangeDamage(uid, damage, ignoreResistances: true);

            _popup.PopupEntity(Loc.GetString("augment-combat-stim-crash"), uid, uid);
        }
    }
}
