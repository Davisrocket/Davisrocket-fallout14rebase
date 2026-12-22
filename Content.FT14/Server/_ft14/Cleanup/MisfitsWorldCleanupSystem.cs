// #Misfits Add - Automatic despawn for puddles, footprints, and giblets to prevent entity accumulation

using Content.Shared.Body; // #Cythisiax Edited - nubody: limbs are organs, one OrganComponent covers giblets
using Content.Shared.Fluids.Components;
using Content.Shared.Throwing;
using Robust.Shared.Spawners;
using Robust.Shared.Timing; // #Cythisiax Added - puddle expiry is tracked here, not with a TimedDespawn component

namespace Content.Server._ft14.Cleanup;

/// <summary>
/// Automatically cleans up entities that would otherwise persist forever and silently
/// accumulate over a long round:
/// <list type="bullet">
///   <item>Blood puddles — created every bleed tick, blood never evaporates (via <see cref="TimedDespawnComponent"/>).</item>
///   <item>Footprints — spawned every step through a puddle (via <see cref="TimedDespawnComponent"/>).</item>
///   <item>Giblets (body parts + organs) — dropped when mobs are gibbed (via <see cref="GibletCleanupComponent"/>).</item>
/// </list>
/// </summary>
public sealed partial class MisfitsWorldCleanupSystem : EntitySystem
{
    // #Cythisiax Added - one-second expiry resolution avoids scanning ten-minute giblets every tick.
    private const float GibletSweepInterval = 1f;
    private float _gibletSweepAccumulator;
    private readonly List<EntityUid> _toStop = new();
    private readonly List<EntityUid> _toDelete = new();

    // #Cythisiax Added - puddle expiry times, kept by this system. The fork added a TimedDespawnComponent on startup,
    // which changed every puddle prototype on spawn (Wizden's UninitializedSaveTest forbids that) and wrote the
    // timer into map saves; on the persistent world a reloaded puddle simply starts a fresh timer.
    [Dependency] private IGameTiming _timing = default!; // #Cythisiax Added - Wizden analyzer RA0051: dependencies are not readonly
    private readonly Dictionary<EntityUid, TimeSpan> _puddleExpiry = new();

    // Puddles (blood, chemicals, water) — 10 minutes gives plenty of time
    // for gameplay interaction (slip, forensics, mopping) before cleanup.
    private const float PuddleLifetime = 600f;

    // Body parts and organs scattered during gibbing — 10 minutes.
    private const float GibletLifetime = 600f;

    public override void Initialize()
    {
        base.Initialize();

        // Covers both regular puddles AND footprint entities (Footstep prototype
        // also carries PuddleComponent).
        SubscribeLocalEvent<PuddleComponent, ComponentStartup>(OnPuddleStartup);
        SubscribeLocalEvent<PuddleComponent, ComponentShutdown>(OnPuddleShutdown); // #Cythisiax Added - stop tracking removed puddles

        // Giblets are thrown with impulse during gibbing. When they land, we tag
        // them for cleanup. This handles the vast majority of gib scenarios.
        SubscribeLocalEvent<OrganComponent, LandEvent>(OnOrganLand); // #Cythisiax Edited - limbs are organs on nubody
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // #Cythisiax Edited - accumulate elapsed time and reuse buffers during periodic cleanup sweeps.
        _gibletSweepAccumulator += frameTime;
        if (_gibletSweepAccumulator < GibletSweepInterval)
            return;

        var elapsed = _gibletSweepAccumulator;
        _gibletSweepAccumulator = 0f;
        _toStop.Clear();
        _toDelete.Clear();

        // #Cythisiax Added - expire tracked puddles (was a TimedDespawnComponent per puddle).
        var now = _timing.CurTime;
        foreach (var (puddle, expiry) in _puddleExpiry)
        {
            if (expiry <= now)
                _toDelete.Add(puddle);
        }

        // #Cythisiax Edited - on Wizden's body every giblet (limb or internal organ) is an organ, so one query covers
        // what the fork split into body parts and organs. A giblet put back into a body stops its cleanup.
        var organs = EntityQueryEnumerator<OrganComponent, GibletCleanupComponent>();
        while (organs.MoveNext(out var uid, out var organ, out var cleanup))
        {
            var body = organ.Body;
            if (body != null)
            {
                _toStop.Add(uid);
                continue;
            }
            if (TerminatingOrDeleted(uid))
                continue;
            cleanup.Accumulator += elapsed;
            if (cleanup.Accumulator >= cleanup.Lifetime)
                _toDelete.Add(uid);
        }

        foreach (var uid in _toStop)
            RemComp<GibletCleanupComponent>(uid);
        foreach (var uid in _toDelete)
            QueueDel(uid);
    }

    private void OnPuddleStartup(EntityUid uid, PuddleComponent comp, ComponentStartup args)
    {
        if (TerminatingOrDeleted(uid))
            return;

        // #Cythisiax Edited - tracked here instead of EnsureComp<TimedDespawnComponent>. A puddle that already has its
        // own TimedDespawn keeps it.
        if (HasComp<TimedDespawnComponent>(uid))
            return;

        _puddleExpiry[uid] = _timing.CurTime + TimeSpan.FromSeconds(PuddleLifetime);
    }

    // #Cythisiax Added
    private void OnPuddleShutdown(EntityUid uid, PuddleComponent comp, ComponentShutdown args)
    {
        _puddleExpiry.Remove(uid);
    }

    private void OnOrganLand(EntityUid uid, OrganComponent comp, ref LandEvent args)
    {
        // Organ is still inside a body — don't despawn.
        var body = comp.Body;
        if (body != null)
            return;

        AddGibletDespawn(uid);
    }

    private void AddGibletDespawn(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid))
            return;

        var cleanup = EnsureComp<GibletCleanupComponent>(uid);
        cleanup.Lifetime = GibletLifetime;
        cleanup.Accumulator = 0f;
    }
}
