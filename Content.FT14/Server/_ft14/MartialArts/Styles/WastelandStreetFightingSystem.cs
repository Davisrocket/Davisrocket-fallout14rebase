// #Misfits Add - Wasteland Street Fighting: dirty brawling with throws, eye pokes, and wheel throws
using Content.Shared._ft14.Grab;
using Content.Shared._ft14.MartialArts;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffect;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Random;
using System.Numerics;

namespace Content.Server._ft14.MartialArts.Styles;

/// <summary>
/// Wasteland Street Fighting — no rules, no honor, just survival.
/// Specializes in throws, dirty tricks, and debilitating finishers.
/// Learned via Training Manual: "Mojave Underground Fight Club Rulebook" (no rules).
/// Combos: DirtyKick (Harm+Disarm), WheelThrow (Grab+Grab), EyePoke (Disarm+Disarm).
/// </summary>
public sealed partial class WastelandStreetFightingSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private SharedMisfitsMartialArtsSystem _martialArts = default!;
    [Dependency] private IRobustRandom _random = default!;

    // Combo handler is called by MisfitsComboDispatcherSystem — no direct subscription here
    // to avoid duplicate directed (Component, Event) registration.

    public void OnComboTriggered(EntityUid uid, MartialArtsKnowledgeComponent comp, MisfitsComboTriggeredEvent args)
    {
        if (comp.MartialArtsForm != MisfitsMartialArtsForms.WastelandStreetFighting || comp.Blocked)
            return;

        var target = args.Target;
        var combo = args.Combo;

        switch (combo.ID)
        {
            case "WastelandDirtyKick":
                // Applies brute damage and a short stun — low-down dirty kick to the shin
                ApplyDamage(uid, target, combo.ExtraDamage, combo.DamageType);
                _stun.TryUpdateStunDuration(target, TimeSpan.FromSeconds(combo.ParalyzeTime));
                _popup.PopupEntity(Loc.GetString("martial-arts-wasteland-dirty-kick", ("target", target)), target, uid, PopupType.Medium);
                break;

            case "WastelandWheelThrow":
                // Requires an active grab; throws the target in a spinning arc
                if (_martialArts.GetGrabStage(uid, target) < GrabStage.Hard)
                {
                    _popup.PopupEntity(Loc.GetString("martial-arts-wasteland-no-grab"), target, uid, PopupType.Medium);
                    break;
                }

                var throwDir = Transform(target).WorldPosition - Transform(uid).WorldPosition;
                if (throwDir == Vector2.Zero)
                {
                    var noise = _random.NextVector2();
                    throwDir = new Vector2(noise.X, 1f);
                }

                _throwing.TryThrow(target, throwDir.Normalized(), combo.ThrownSpeed, uid);
                ApplyDamage(uid, target, combo.ExtraDamage, combo.DamageType);
                _stun.TryKnockdown(target, TimeSpan.FromSeconds(combo.ParalyzeTime), true);
                _popup.PopupEntity(Loc.GetString("martial-arts-wasteland-wheel-throw", ("target", target)), target, uid, PopupType.Medium);
                break;

            case "WastelandEyePoke":
                // Attempt a temporary blindness status effect
                _status.TryAddStatusEffect(target, "TemporaryBlindness",
                    TimeSpan.FromSeconds(combo.ParalyzeTime), true, "TemporaryBlindness");
                if (combo.StaminaDamage > 0)
                    _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: uid);
                _popup.PopupEntity(Loc.GetString("martial-arts-wasteland-eye-poke", ("target", target)), target, uid, PopupType.Medium);
                break;
        }
    }

    private void ApplyDamage(EntityUid uid, EntityUid target, float amount, string type)
    {
        if (amount <= 0)
            return;

        var dmg = new DamageSpecifier();
        dmg.DamageDict.Add(type, amount);
        _damageable.TryChangeDamage(target, dmg, origin: uid);
    }
}
