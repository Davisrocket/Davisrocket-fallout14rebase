using Content.Shared._ft14.Weapons;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
// #Misfits Fix - Use concrete HitscanBatteryAmmoProviderComponent; abstract BatteryAmmoProviderComponent
// is not resolvable via TryComp in Robust ECS and caused NullReferenceException during entity spawn preview.

// #Misfits Add - Handles fire cost multiplier for guns with GunDamageBonusComponent.
// When a cell is inserted into a gun that has a FireCostMultiplier, the cell's
// FireCost is scaled up so fewer shots are available. Restored on ejection.
// Bonus damage is applied separately in GunSystem.cs (server-side hitscan hit path).

namespace Content.Shared._ft14.Weapons;

public sealed partial class GunDamageBonusSystem : EntitySystem
{
    private const string MagazineSlot = "gun_magazine";

    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedGunSystem _gun = default!;

    public override void Initialize()
    {
        base.Initialize();

        // The cell fires its own beam; once it has handed its ammo over, swap beams for the gun's override.
        SubscribeLocalEvent<GunDamageBonusComponent, TakeAmmoEvent>(OnTakeAmmo, after: new[] { typeof(SharedGunSystem) });

        // Listen for cell insertion/ejection on guns that have the bonus component
        SubscribeLocalEvent<GunDamageBonusComponent, EntInsertedIntoContainerMessage>(OnMagInserted);
        SubscribeLocalEvent<GunDamageBonusComponent, EntRemovedFromContainerMessage>(OnMagRemoved);
        SubscribeLocalEvent<GunDamageBonusComponent, ComponentStartup>(OnStartup);
    }

    // #Cythisiax Added - hitscanProtoOverride was never read after the Wizden port, so every gun fired its cell's red beam.
    // Server only; the client never looks at the hitscan entity, it just gets the HitscanEvent.
    private void OnTakeAmmo(EntityUid uid, GunDamageBonusComponent comp, TakeAmmoEvent args)
    {
        if (!_net.IsServer)
            return;

        if (comp.HitscanProtoOverride is { } overrideProto)
            ReplaceHitscans(comp, overrideProto, args);

        // #Cythisiax Added - bonusDamage was never applied after the port, so Wattz 2000/3000 hit as hard as the AER-15.
        // Each shot spawns its own hitscan entity, so add the gun's flat bonus to that beam's damage.
        // (HitscanBasicDamageSystem owns HitscanRaycastFiredEvent on the beam, so this can't hook the hit itself.)
        if (comp.BonusDamage is not { } bonus)
            return;

        foreach (var (ammoEnt, _) in args.Ammo)
        {
            if (ammoEnt is { } beam && TryComp<HitscanBasicDamageComponent>(beam, out var dmg))
                dmg.Damage = dmg.Damage + bonus;
        }
    }

    private void ReplaceHitscans(GunDamageBonusComponent comp, string overrideProto, TakeAmmoEvent args)
    {
        for (var i = 0; i < args.Ammo.Count; i++)
        {
            var (ammoEnt, shootable) = args.Ammo[i];
            if (ammoEnt == null || shootable is not HitscanAmmoComponent)
                continue;

            var replacement = SpawnAtPosition(overrideProto, args.Coordinates);
            Del(ammoEnt.Value);
            args.Ammo[i] = (replacement, _gun.EnsureShootable(replacement));
        }
    }

    /// <summary>
    /// On map init / startup, apply multiplier to any already-inserted cell.
    /// </summary>
    private void OnStartup(EntityUid uid, GunDamageBonusComponent comp, ComponentStartup args)
    {
        if (comp.FireCostMultiplier == 1.0f)
            return;

        // Check if there's already a cell in the magazine slot
        if (!TryComp<ContainerManagerComponent>(uid, out var containers))
            return;

        if (!containers.Containers.TryGetValue(MagazineSlot, out var container))
            return;

        foreach (var ent in container.ContainedEntities)
        {
            ApplyFireCostMultiplier(uid, ent, comp);
            break; // Only one cell per slot
        }
    }

    private void OnMagInserted(EntityUid uid, GunDamageBonusComponent comp, EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != MagazineSlot)
            return;

        if (comp.FireCostMultiplier == 1.0f)
            return;

        ApplyFireCostMultiplier(uid, args.Entity, comp);
    }

    private void OnMagRemoved(EntityUid uid, GunDamageBonusComponent comp, EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != MagazineSlot)
            return;

        RestoreFireCost(args.Entity, comp);
    }

    /// <summary>
    /// Multiply the cell's FireCost and store the original value for restoration.
    /// </summary>
    private void ApplyFireCostMultiplier(EntityUid gunUid, EntityUid cellUid, GunDamageBonusComponent comp)
    {
        if (!TryComp<BatteryAmmoProviderComponent>(cellUid, out var battery)) // #Cythisiax Edited - Wizden folded HitscanBatteryAmmoProvider into BatteryAmmoProvider
            return;

        // Store original cost before modifying
        comp.OriginalFireCost = battery.FireCost;
        battery.FireCost *= comp.FireCostMultiplier;
        Dirty(cellUid, battery);
    }

    /// <summary>
    /// Restore the cell's original FireCost when ejected from the gun.
    /// </summary>
    private void RestoreFireCost(EntityUid cellUid, GunDamageBonusComponent comp)
    {
        if (comp.OriginalFireCost == null)
            return;

        if (!TryComp<BatteryAmmoProviderComponent>(cellUid, out var battery)) // #Cythisiax Edited - Wizden folded HitscanBatteryAmmoProvider into BatteryAmmoProvider
            return;

        battery.FireCost = comp.OriginalFireCost.Value;
        comp.OriginalFireCost = null;
        Dirty(cellUid, battery);
    }
}
