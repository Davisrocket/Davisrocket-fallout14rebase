// #Cythisiax Edited - Wizden moved FlammableComponent and IgnitedEvent to Content.Shared.Atmos
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._ft14.Fire;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Projectiles;
using Robust.Shared.Random;

namespace Content.Server._ft14.Fire;

/// <summary>
/// Handles volatile fuel containers exploding when ignited or shot.
/// Also checks wielder inventory when the wielder catches fire.
/// </summary>
public sealed partial class VolatileFuelContainerSystem : EntitySystem
{
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        // Direct ignition of the container entity itself.
        SubscribeLocalEvent<VolatileFuelContainerComponent, IgnitedEvent>(OnDirectIgnited);

        // Projectile hit on the container.
        SubscribeLocalEvent<VolatileFuelContainerComponent, ProjectileHitEvent>(OnProjectileHit);

        // When a wielder catches fire, check their hands and inventory for volatile fuel.
        SubscribeLocalEvent<FlammableComponent, IgnitedEvent>(OnWielderIgnited);
    }

    private void OnDirectIgnited(Entity<VolatileFuelContainerComponent> ent, ref IgnitedEvent args)
    {
        if (!HasFlammableFuel(ent))
            return;

        if (!_random.Prob(ent.Comp.IgniteChance))
            return;

        Detonate(ent);
    }

    private void OnProjectileHit(Entity<VolatileFuelContainerComponent> ent, ref ProjectileHitEvent args)
    {
        if (!HasFlammableFuel(ent))
            return;

        if (!_random.Prob(ent.Comp.ShotChance))
            return;

        Detonate(ent);
    }

    /// <summary>
    /// When a player/mob catches fire, scan their hands and inventory slots
    /// for volatile fuel containers that might explode.
    /// </summary>
    private void OnWielderIgnited(Entity<FlammableComponent> ent, ref IgnitedEvent args)
    {
        // Check held items.
        foreach (var held in _hands.EnumerateHeld(ent.Owner)) // #Cythisiax Edited - Wizden hands API
        {
            if (
                TryComp<VolatileFuelContainerComponent>(held, out var vol) &&
                HasFlammableFuel((held, vol)) &&
                _random.Prob(vol.IgniteChance))
            {
                Detonate((held, vol));
            }
        }

        // Check inventory slots.
        if (_inventory.TryGetContainerSlotEnumerator(ent.Owner, out var slots))
        {
            while (slots.MoveNext(out var slot))
            {
                if (slot.ContainedEntity is { } item &&
                    TryComp<VolatileFuelContainerComponent>(item, out var vol) &&
                    HasFlammableFuel((item, vol)) &&
                    _random.Prob(vol.IgniteChance))
                {
                    Detonate((item, vol));
                }
            }
        }
    }

    private bool HasFlammableFuel(Entity<VolatileFuelContainerComponent> ent)
    {
        if (!TryComp<SolutionManagerComponent>(ent.Owner, out var manager)) // #Cythisiax Edited - Wizden solution manager
            return false;

        if (ent.Comp.SolutionId != null)
        {
            if (!_solution.TryGetSolution(ent.Owner, ent.Comp.SolutionId, out _, out var solution))
                return false;

            foreach (var reagent in ent.Comp.FlammableReagents)
            {
                if (solution.ContainsPrototype(reagent))
                    return true;
            }

            return false;
        }

        foreach (var (_, sol) in _solution.EnumerateSolutions((ent.Owner, manager)))
        {
            foreach (var reagent in ent.Comp.FlammableReagents)
            {
                if (sol.Comp.Solution.ContainsPrototype(reagent))
                    return true;
            }
        }

        return false;
    }

    private void Detonate(Entity<VolatileFuelContainerComponent> ent)
    {
        _explosion.QueueExplosion(
            ent.Owner,
            ent.Comp.ExplosionPrototype,
            ent.Comp.TotalIntensity,
            ent.Comp.Dropoff,
            ent.Comp.MaxTileIntensity
        );

        QueueDel(ent);
    }
}
