// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared.Body.Components; // #Cythisiax Added - Wizden namespace
using Content.Shared.Body.Systems; // #Cythisiax Added - Wizden namespace
using Content.Shared.Damage.Components; // #Cythisiax Added - Wizden namespace
using Content.Shared.Damage.Systems; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Abilities;

/// <summary>
/// Handles <see cref="MendingTouchActionComponent"/>: transfers a portion of a target's
/// physical injuries onto the user, or heals the user themselves at the cost of blood.
/// Lives on the server because the self-heal needs the bloodstream.
/// </summary>
public sealed partial class MendingTouchActionSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MendingTouchActionComponent, MendingTouchActionEvent>(OnMend);
    }

    private void OnMend(Entity<MendingTouchActionComponent> ent, ref MendingTouchActionEvent args)
    {
        var user = args.Performer;
        var target = args.Target;

        if (user == target)
        {
            MendSelf(ent, user, ref args);
            return;
        }

        if (!TryComp<DamageableComponent>(target, out var damage))
            return;

        // Pull up to Amount of the target's physical injuries into a specifier.
        var transfer = CollectDamage(ent, (target, damage)); // #Cythisiax Edited - Wizden damage read via system

        var ident = Identity.Entity(target, EntityManager);
        if (transfer.DamageDict.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("MutationMendingTouch-nothing", ("target", ident)), user, user);
            return;
        }

        // Heal the target, take those same wounds onto yourself.
        _damageable.TryChangeDamage(target, transfer * -1f, ignoreResistances: true, interruptsDoAfters: false);
        _damageable.TryChangeDamage(user, transfer, ignoreResistances: true, interruptsDoAfters: false);

        _actions.StartUseDelay(ent.Owner);
        args.Handled = true;

        _popup.PopupEntity(Loc.GetString("MutationMendingTouch-mended", ("target", ident)), user, user);
    }

    /// <summary>
    /// Self-mending: heal your own physical injuries, paying with a chunk of your blood.
    /// </summary>
    private void MendSelf(Entity<MendingTouchActionComponent> ent, EntityUid user, ref MendingTouchActionEvent args)
    {
        if (!TryComp<DamageableComponent>(user, out var damage) ||
            !TryComp<BloodstreamComponent>(user, out var bloodstream))
            return;

        var heal = CollectDamage(ent, (user, damage)); // #Cythisiax Edited - Wizden damage read via system
        if (heal.DamageDict.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("MutationMendingTouch-self-nothing"), user, user);
            return;
        }

        _damageable.TryChangeDamage(user, heal * -1f, ignoreResistances: true, interruptsDoAfters: false);

        // the wounds have to go somewhere: drain a fraction of max blood volume
        var cost = bloodstream.BloodReferenceSolution.Volume * ent.Comp.SelfBloodFraction; // #Cythisiax Edited - Wizden normal blood volume
        _blood.TryModifyBloodLevel((user, bloodstream), -cost); // #Cythisiax Edited - Wizden signature

        _actions.StartUseDelay(ent.Owner);
        args.Handled = true;

        _popup.PopupEntity(Loc.GetString("MutationMendingTouch-self"), user, user, PopupType.MediumCaution);
    }

    /// <summary>
    /// Collects up to Amount of the allowed damage types from a damageable into a specifier.
    /// </summary>
    private DamageSpecifier CollectDamage(Entity<MendingTouchActionComponent> ent, Entity<DamageableComponent> damage)
    {
        var collected = new DamageSpecifier();
        var remaining = FixedPoint2.New(ent.Comp.Amount);
        foreach (var (type, amount) in _damageable.GetAllDamage(damage.AsNullable()).DamageDict)
        {
            if (remaining <= FixedPoint2.Zero)
                break;
            if (amount <= FixedPoint2.Zero || !ent.Comp.Types.Contains(type))
                continue;

            var take = amount < remaining ? amount : remaining;
            collected.DamageDict[type] = take;
            remaining -= take;
        }
        return collected;
    }
}
