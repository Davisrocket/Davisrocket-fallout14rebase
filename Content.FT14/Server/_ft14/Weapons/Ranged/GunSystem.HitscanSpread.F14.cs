// #Cythisiax Added - HitscanSpread (tri-beam and prism rifles) was never read after the Wizden port, so they fired one beam
using Content.Shared._ft14.Weapons;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Weapons.Ranged.Components;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    /// <summary>
    /// Traces the beam once, or once per ray fanned around the shot direction if the gun has a HitscanSpread.
    /// Every ray deals the full damage; charge is only paid once per trigger pull.
    /// </summary>
    private void TraceHitscanSpread(Entity<GunComponent> gun, EntityUid hitscan, HitscanTraceEvent args)
    {
        if (!TryComp<HitscanSpreadComponent>(gun, out var spread) || spread.Count <= 1)
        {
            RaiseLocalEvent(hitscan, ref args);
            return;
        }

        var shotAngle = args.ShotDirection.ToAngle();
        var angles = LinearSpread(shotAngle - spread.Spread / 2, shotAngle + spread.Spread / 2, spread.Count);

        foreach (var angle in angles)
        {
            // the rays share one beam entity, so give each its own reflection budget
            if (TryComp<HitscanReflectComponent>(hitscan, out var reflect))
                reflect.CurrentReflections = 0;

            var ray = args;
            ray.ShotDirection = angle.ToVec();
            RaiseLocalEvent(hitscan, ref ray);
        }
    }
}
