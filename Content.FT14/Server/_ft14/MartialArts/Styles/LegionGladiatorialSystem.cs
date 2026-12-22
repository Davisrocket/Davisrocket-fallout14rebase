// #Misfits Add - Legion Gladiatorial combat: brutal slam, sweep, crushing blow, and choke combos
using Content.Shared._ft14.Grab;
using Content.Shared._ft14.MartialArts;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;

namespace Content.Server._ft14.MartialArts.Styles;

/// <summary>
/// Legion Gladiatorial Combat — the brutal melee doctrine of Caesar's Legion.
/// Centurions and Legates begin with this style. Focuses on throws, ground-slams, and choke kills.
/// Combos: BodySlam (Harm+Disarm+Grab), FootSweep (Disarm+Disarm), CrushingBlow (Harm+Harm+Harm), NeckGrip (Grab at Suffocate).
/// </summary>
public sealed partial class LegionGladiatorialSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedMisfitsMartialArtsSystem _martialArts = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    // Combo handler is called by MisfitsComboDispatcherSystem — no direct subscription here
    // to avoid duplicate directed (Component, Event) registration.

    public void OnComboTriggered(EntityUid uid, MartialArtsKnowledgeComponent comp, MisfitsComboTriggeredEvent args)
    {
        if (comp.MartialArtsForm != MisfitsMartialArtsForms.LegionGladiatorial || comp.Blocked)
            return;

        var target = args.Target;
        var combo = args.Combo;

        switch (combo.ID)
        {
            case "LegionBodySlam":
                ExecuteBodySlam(uid, target, combo);
                break;
            case "LegionFootSweep":
                ExecuteFootSweep(uid, target, combo);
                break;
            case "LegionCrushingBlow":
                ExecuteCrushingBlow(uid, target, combo);
                break;
            case "LegionNeckGrip":
                ExecuteNeckGrip(uid, target, combo);
                break;
        }
    }

    /// <summary>Body Slam: Harm+Disarm+Grab — throw target forward, deal blunt + stun.</summary>
    private void ExecuteBodySlam(EntityUid uid, EntityUid target, MisfitsComboPrototype combo)
    {
        var dir = (Transform(target).WorldPosition - Transform(uid).WorldPosition).Normalized();

        if (_martialArts.GetGrabStage(uid, target) == GrabStage.No)
            return;

        ApplyComboEffects(uid, target, combo);
        _throwing.TryThrow(target, dir * 3f, combo.ThrownSpeed, uid);
        _stun.TryKnockdown(target, TimeSpan.FromSeconds(combo.ParalyzeTime), true);
        _popup.PopupEntity(Loc.GetString("martial-arts-legion-body-slam", ("target", target)), target, uid, PopupType.Medium);
    }

    /// <summary>Foot Sweep: Disarm+Disarm — sweep the legs, prone the target.</summary>
    private void ExecuteFootSweep(EntityUid uid, EntityUid target, MisfitsComboPrototype combo)
    {
        ApplyComboEffects(uid, target, combo);
        _stun.TryKnockdown(target, TimeSpan.FromSeconds(combo.ParalyzeTime), true);
        _popup.PopupEntity(Loc.GetString("martial-arts-legion-foot-sweep", ("target", target)), target, uid, PopupType.Medium);
    }

    /// <summary>Crushing Blow: Harm+Harm+Harm — heavy consecutive strike, high blunt + stamina crash.</summary>
    private void ExecuteCrushingBlow(EntityUid uid, EntityUid target, MisfitsComboPrototype combo)
    {
        ApplyComboEffects(uid, target, combo);
        _stun.TryUpdateStunDuration(target, TimeSpan.FromSeconds(combo.ParalyzeTime));
        _popup.PopupEntity(Loc.GetString("martial-arts-legion-crushing-blow", ("target", target)), target, uid, PopupType.Medium);
    }

    /// <summary>Neck Grip: Grab while already at Suffocate — deals heavy damage and drops all items.</summary>
    private void ExecuteNeckGrip(EntityUid uid, EntityUid target, MisfitsComboPrototype combo)
    {
        if (_martialArts.GetGrabStage(uid, target) < GrabStage.Suffocate)
            return;

        if (combo.DropItems)
            _martialArts.DropHeldItems(target);

        ApplyComboEffects(uid, target, combo);
        _popup.PopupEntity(Loc.GetString("martial-arts-legion-neck-grip", ("target", target)), target, uid, PopupType.LargeCaution);
    }

    private void ApplyComboEffects(EntityUid uid, EntityUid target, MisfitsComboPrototype combo)
    {
        if (combo.ExtraDamage > 0)
        {
            var dmg = new DamageSpecifier();
            dmg.DamageDict.Add(combo.DamageType, combo.ExtraDamage);
            _damageable.TryChangeDamage(target, dmg, origin: uid);
        }

        if (combo.StaminaDamage > 0)
            _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: uid);
    }
}
