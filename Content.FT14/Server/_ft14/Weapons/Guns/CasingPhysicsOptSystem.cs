// #Cythisiax Edited - ported onto Wizden. The fork version was a tripwire for its client-side casings: it logged an error for every spent
// casing the server still spawned and kept only 3 of them for the whole server. Wizden spawns real casing entities on the server, so that would
// have deleted nearly every casing and spammed the log. This version keeps the idea (a server-wide cap on spent casings lying around, which
// matters on a 24/7 world) with a cap you can change, and only touches casings that are on the ground.
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;

namespace Content.Server._ft14.Weapons.Guns;

public sealed partial class CasingPhysicsOptSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    // oldest first, so the oldest casing is the one that goes when the cap is hit
    private readonly Queue<EntityUid> _casingQueue = new();
    private readonly HashSet<EntityUid> _tracked = new();
    private int _maxCasings;

    public override void Initialize()
    {
        base.Initialize();

        // Ejected casings are thrown a tiny bit, so they land once and stay where they fell.
        SubscribeLocalEvent<CartridgeAmmoComponent, LandEvent>(OnCasingLand);
        SubscribeLocalEvent<CartridgeAmmoComponent, ComponentShutdown>(OnCasingShutdown);

        Subs.CVar(_cfg, CasingCVars.MaxSpentCasings, value =>
        {
            _maxCasings = value;
            TrimCasings();
        }, true);
    }

    private void OnCasingLand(Entity<CartridgeAmmoComponent> ent, ref LandEvent args)
    {
        if (!ent.Comp.Spent)
            return;

        if (_tracked.Add(ent.Owner))
            _casingQueue.Enqueue(ent.Owner);

        TrimCasings();
    }

    private void OnCasingShutdown(Entity<CartridgeAmmoComponent> ent, ref ComponentShutdown args)
    {
        // deleted casings are skipped when they reach the front of the queue, this just frees the set entry
        _tracked.Remove(ent.Owner);
    }

    /// <summary>
    /// Delete the oldest spent casings while there are more than the cap.
    /// Casings someone picked up, or that are already gone, don't count.
    /// </summary>
    private void TrimCasings()
    {
        // a cap of zero or less means no cap
        if (_maxCasings <= 0)
            return;

        while (_tracked.Count > _maxCasings && _casingQueue.TryDequeue(out var oldest))
        {
            if (!_tracked.Remove(oldest))
                continue;

            if (TerminatingOrDeleted(oldest) || _container.IsEntityInContainer(oldest))
                continue;

            QueueDel(oldest);
        }
    }
}
