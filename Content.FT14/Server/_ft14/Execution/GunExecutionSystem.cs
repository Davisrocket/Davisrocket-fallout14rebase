// #Misfits Add - Adds a point-blank gun execution verb when pointing a gun at an
// incapacitated target, consuming one round and applying lethal damage.
// Ported and adapted from Goob-Station (Content.Goobstation.Shared.Execution.SharedGunExecutionSystem).
// Simplified to server-only to avoid prediction complexity; camera recoil omitted.
// #Cythisiax Edited - merged onto Wizden's SharedExecutionSystem: CanBeExecuted and AttemptExecutionStartEvent come from
// there, the melee execution stays Wizden's, and only the gun part lives here.

using System.Linq;
using Content.Shared._ft14.Execution;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Execution;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Suicide;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Execution;

/// <summary>
/// Adds a "Execute" utility verb to guns when targeting an incapacitated mob.
/// A 4-second DoAfter consumes one round and deals lethal damage.
/// </summary>
public sealed partial class GunExecutionSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedSuicideSystem _suicide = default!;
    [Dependency] private SharedExecutionSystem _execution = default!;
    [Dependency] private SharedGunSystem _gunSystem = default!;
    [Dependency] private IComponentFactory _componentFactory = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    // How long the execution animation plays before firing.
    private static readonly TimeSpan GunExecutionTime = TimeSpan.FromSeconds(4);

    // #Cythisiax Added - fixed sounds: GunComponent is Access-restricted to SharedGunSystem, so the gun's own sounds can't be read here.
    private static readonly SoundSpecifier EmptySound = new SoundPathSpecifier("/Audio/Weapons/Guns/Empty/empty.ogg");
    private static readonly SoundSpecifier GunshotSound = new SoundPathSpecifier("/Audio/Weapons/Guns/Gunshots/pistol.ogg");

    private static readonly ProtoId<DamageTypePrototype> FallbackDamageType = "Blunt";
    private static readonly ProtoId<DamageTypePrototype> StructuralDamageType = "Structural";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GunComponent, GetVerbsEvent<UtilityVerb>>(OnGetVerbs);
        SubscribeLocalEvent<GunComponent, GunExecutionDoAfterEvent>(OnDoAfter);
    }

    // ── Verb ─────────────────────────────────────────────────────────────────

    private void OnGetVerbs(EntityUid uid, GunComponent gun, GetVerbsEvent<UtilityVerb> args)
    {
        if (args.Hands == null || args.Using == null || !args.CanAccess || !args.CanInteract)
            return;

        var weapon = args.Using.Value;
        var attacker = args.User;
        var victim = args.Target;

        // GetVerbsEvent is raised on the target, the user and the held item; only react on the held gun itself.
        if (weapon != uid)
            return;

        // Blacklisted guns can't execute.
        if (HasComp<GunExecutionBlacklistComponent>(weapon)
            || !CanExecuteWithGun((weapon, gun), victim, attacker))
            return;

        var verb = new UtilityVerb
        {
            Act = () => TryStartExecutionDoAfter((weapon, gun), victim, attacker),
            Impact = LogImpact.High,
            Text = Loc.GetString("execution-verb-name"),
            Message = Loc.GetString("execution-verb-message"),
        };

        args.Verbs.Add(verb);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private bool CanExecuteWithGun(Entity<GunComponent> weapon, EntityUid victim, EntityUid attacker)
    {
        // Re-use Wizden's shared execution check (victim incapacitated, attacker can attack, etc.)
        if (!_execution.CanBeExecuted(victim, attacker))
            return false;

        // Gun must be ready to fire (an empty chamber is only discovered when the shot is taken).
        return _gunSystem.CanShoot(weapon.Comp);
    }

    private void TryStartExecutionDoAfter(Entity<GunComponent> weapon, EntityUid victim, EntityUid attacker)
    {
        if (!CanExecuteWithGun(weapon, victim, attacker))
            return;

        // Same veto hook as Wizden's melee execution (e.g. cuffs that must break first).
        var attempt = new AttemptExecutionStartEvent(attacker, weapon.Owner);
        RaiseLocalEvent(victim, ref attempt);
        if (attempt.Cancelled)
        {
            if (attempt.CancelledMessage != null)
                _popup.PopupEntity(Loc.GetString(attempt.CancelledMessage.Value), victim, PopupType.MediumCaution);
            return;
        }

        // Show flavour popups.
        if (attacker == victim)
            ShowPopup("suicide-popup-gun-initial-internal", "suicide-popup-gun-initial-external", attacker, victim, weapon);
        else
            ShowPopup("execution-popup-gun-initial-internal", "execution-popup-gun-initial-external", attacker, victim, weapon);

        var doAfterArgs = new DoAfterArgs(EntityManager, attacker, GunExecutionTime,
            new GunExecutionDoAfterEvent(), weapon.Owner, target: victim, used: weapon.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    // ── DoAfter ───────────────────────────────────────────────────────────────

    private void OnDoAfter(Entity<GunComponent> ent, ref GunExecutionDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Used == null || args.Target == null)
            return;

        var attacker = args.User;
        var victim = args.Target.Value;
        var weapon = ent.Owner;

        if (!CanExecuteWithGun(ent, victim, attacker)
            || !TryComp<DamageableComponent>(victim, out var damageable))
            return;

        // Take one round from the gun.
        var fromCoords = Transform(attacker).Coordinates;
        var ammoEv = new TakeAmmoEvent(1, new List<(EntityUid? Entity, IShootable Shootable)>(), fromCoords, attacker);
        RaiseLocalEvent(weapon, ammoEv);

        if (ammoEv.Ammo.Count == 0)
        {
            _audio.PlayPvs(EmptySound, weapon);
            ShowPopup("execution-popup-gun-empty", "execution-popup-gun-empty", attacker, victim, ent);
            return;
        }

        // Determine damage type from the projectile prototype.
        var mainDamageType = GetMainDamageType(ammoEv.Ammo[0]);

        if (attacker == victim)
            ShowPopup("suicide-popup-gun-complete-internal", "suicide-popup-gun-complete-external", attacker, victim, ent);
        else
            ShowPopup("execution-popup-gun-complete-internal", "execution-popup-gun-complete-external", attacker, victim, ent);

        _audio.PlayPvs(GunshotSound, weapon);
        _suicide.ApplyLethalDamage((victim, damageable), mainDamageType);

        args.Handled = true;
    }

    // ── Private utils ─────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the dominant damage type for the given ammo entry so we can pass
    /// it to <see cref="SharedSuicideSystem.ApplyLethalDamage(Entity{DamageableComponent}, ProtoId{DamageTypePrototype}?)"/>.
    /// Falls back to "Blunt" if nothing meaningful is found.
    /// </summary>
    private ProtoId<DamageTypePrototype> GetMainDamageType((EntityUid? Entity, IShootable Shootable) ammo)
    {
        DamageSpecifier? damage = null;

        switch (ammo.Shootable)
        {
            // CartridgeAmmoComponent derives from AmmoComponent, so it has to come first.
            case CartridgeAmmoComponent cartridge:
            {
                if (cartridge.Spent)
                    return FallbackDamageType; // spent cartridge - treat as empty

                if (_prototypeManager.TryIndex(cartridge.Prototype, out var proto)
                    && proto.TryGetComponent<ProjectileComponent>(out var projectile, _componentFactory))
                {
                    damage = projectile.Damage;
                }

                cartridge.Spent = true;
                if (ammo.Entity is { } cartridgeUid)
                {
                    _appearance.SetData(cartridgeUid, AmmoVisuals.Spent, true);
                    Dirty(cartridgeUid, cartridge);
                }
                break;
            }
            case AmmoComponent:
            {
                if (ammo.Entity is { } ammoUid)
                {
                    if (TryComp<ProjectileComponent>(ammoUid, out var projectile))
                        damage = projectile.Damage;

                    Del(ammoUid);
                }
                break;
            }
        }

        if (damage == null || damage.DamageDict.Count == 0)
            return FallbackDamageType;

        // Pick the damage type with the highest value (structural is never used on a person).
        var best = damage.DamageDict
            .Where(kv => kv.Key != StructuralDamageType)
            .OrderByDescending(kv => kv.Value)
            .Select(kv => (ProtoId<DamageTypePrototype>?) kv.Key)
            .FirstOrDefault();

        return best ?? FallbackDamageType;
    }

    private void ShowPopup(string internalKey, string externalKey, EntityUid attacker, EntityUid victim, EntityUid weapon)
    {
        var attackerName = Identity.Entity(attacker, EntityManager);
        var victimName = Identity.Entity(victim, EntityManager);

        _popup.PopupEntity(
            Loc.GetString(internalKey, ("attacker", attackerName), ("victim", victimName), ("weapon", weapon)),
            Loc.GetString(externalKey, ("attacker", attackerName), ("victim", victimName), ("weapon", weapon)),
            attacker,
            attacker,
            PopupType.MediumCaution);
    }
}
