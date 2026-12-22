// #Cythisiax Added - ported from fork Content.Shared/_Misfits/SuperMutant/SharedMutantPhysiologySystem.cs
// Thrown-damage multiplier not wired: Wizden's SharedDamageOtherOnHitSystem raises no GetThrowingDamageEvent.
using Content.Shared._ft14.PowerArmor;
using Content.Shared._ft14.Weapons; // #Cythisiax Added - review 16: melee damage relay
using Content.Shared.Damage;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.SuperMutant;

/// <summary>
/// Makes the mutant body rules work. Melee and thrown hits get stronger, throws go faster,
/// and melee hits on someone in power armour get an extra kick.
/// </summary>
public sealed partial class SharedMutantPhysiologySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private const string StructuralType = "Structural";

    // who just swung at a power armour wearer, so the damage that lands right after gets the boost
    private readonly Dictionary<EntityUid, (EntityUid Attacker, float Multiplier, GameTick Tick)> _pendingPowerArmorHits = new();

    public override void Initialize()
    {
        base.Initialize();

        // the melee event goes to the weapon first and then the user, so hooking the user means it only counts once, held weapon or bare fists
        SubscribeLocalEvent<MeleeWeaponComponent, GetMeleeDamageEvent>(OnGetMeleeDamage); // #Cythisiax Edited - Wizden raises this on the weapon, not the attacker; listen on every melee weapon so held weapons count too
        SubscribeLocalEvent<MutantPhysiologyComponent, BeforeThrowEvent>(OnBeforeThrow);
        SubscribeLocalEvent<PowerArmorWornComponent, AttackedEvent>(OnPowerArmorAttacked);
        SubscribeLocalEvent<PowerArmorWornComponent, ComponentShutdown>(OnPowerArmorRemoved); // #Cythisiax Added - forget hits on someone who took the armour off or is gone
        SubscribeLocalEvent<PowerArmorWornComponent, DamageModifyEvent>(OnPowerArmorDamageModify,
            before: [typeof(InventorySystem)]);
    }

    private void OnGetMeleeDamage(Entity<MeleeWeaponComponent> ent, ref GetMeleeDamageEvent args)
    {
        // #Cythisiax Added - review 16: sole (MeleeWeapon, GetMeleeDamage) subscriber; relay to the attacker for other FT14 multipliers (combat stim)
        var relay = new UserMeleeDamageMultiplierEvent(ent.Owner, args.User);
        RaiseLocalEvent(args.User, ref relay);
        if (relay.Multiplier != 1f)
            args.Damage *= relay.Multiplier;

        // the weapon is the mutant itself for bare-handed swings
        if (!TryComp<MutantPhysiologyComponent>(args.User, out var mutant))
            return;

        args.Modifiers.Add(BuildModifierSet(mutant.MeleeMultiplier, mutant.MeleeMultiplier * mutant.StructuralMultiplier));
    }

    private void OnBeforeThrow(Entity<MutantPhysiologyComponent> ent, ref BeforeThrowEvent args)
    {
        if (ent.Comp.ThrowSpeedMultiplier > 0f)
            args.ThrowSpeed *= ent.Comp.ThrowSpeedMultiplier;
    }

    private void OnPowerArmorAttacked(Entity<PowerArmorWornComponent> ent, ref AttackedEvent args)
    {
        if (!TryComp<MutantPhysiologyComponent>(args.User, out var mutant) || mutant.PowerArmorMultiplier == 1f)
            return;

        // #Cythisiax Fixed - drop leftovers from swings that never did damage so the list can't grow all round
        if (_pendingPowerArmorHits.Count > 32)
        {
            var now = _timing.CurTick;
            foreach (var (victim, old) in _pendingPowerArmorHits)
            {
                if (old.Tick != now)
                    _pendingPowerArmorHits.Remove(victim);
            }
        }

        // the melee code applies the damage straight after this, in the same tick
        _pendingPowerArmorHits[ent.Owner] = (args.User, mutant.PowerArmorMultiplier, _timing.CurTick);
    }

    private void OnPowerArmorRemoved(Entity<PowerArmorWornComponent> ent, ref ComponentShutdown args)
    {
        _pendingPowerArmorHits.Remove(ent.Owner);
    }

    private void OnPowerArmorDamageModify(Entity<PowerArmorWornComponent> ent, ref DamageModifyEvent args)
    {
        if (!_pendingPowerArmorHits.Remove(ent.Owner, out var pending))
            return;

        // only the hit from that same swing, nothing that shows up later
        if (pending.Tick != _timing.CurTick || args.Origin != pending.Attacker)
            return;

        args.Damage *= pending.Multiplier;
    }

    /// <summary>
    /// Makes a damage multiplier that covers every damage type, with its own number for Structural.
    /// </summary>
    private DamageModifierSet BuildModifierSet(float multiplier, float structuralMultiplier)
    {
        var set = new DamageModifierSet();
        foreach (var type in _prototype.EnumeratePrototypes<DamageTypePrototype>())
        {
            set.Coefficients[type.ID] = type.ID == StructuralType ? structuralMultiplier : multiplier;
        }

        return set;
    }
}
