using Content.Shared._ft14.Vehicles;
using Content.Shared.Damage.Systems;
using Content.Shared.Buckle;
using Content.Shared.Damage;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Vehicle.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Events;

namespace Content.Server._ft14.RoadSpikes;

/// <summary>
/// Handles the vehicle-specific response when a motorbike crosses road spikes.
/// </summary>
public sealed partial class RoadSpikesSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoadSpikesComponent, StartCollideEvent>(OnStartCollide);
    }

    private void OnStartCollide(Entity<RoadSpikesComponent> ent, ref StartCollideEvent args)
    {
        if (!TryHitMotorbike(ent, args.OtherEntity))
            return;

        // Consume the spikes here just as the normal shard trigger does for pedestrians.
        QueueDel(ent);
    }

    private bool TryHitMotorbike(Entity<RoadSpikesComponent> ent, EntityUid bike)
    {
        if (!HasComp<MotorbikeComponent>(bike) ||
            !TryComp<VehicleComponent>(bike, out var vehicle))
        {
            return false;
        }

        if (ent.Comp.Triggered)
            return false;

        ent.Comp.Triggered = true;
        _damageable.TryChangeDamage(bike, ent.Comp.BikeDamage, origin: ent);
        _audio.PlayPvs(ent.Comp.ImpactSound, bike);

        if (vehicle.Operator is not { } rider)
            return true;

        _popup.PopupEntity(Loc.GetString(ent.Comp.RiderWarning), bike, rider, PopupType.LargeCaution);
        _buckle.Unbuckle(rider, null);
        _stun.TryKnockdown(rider, ent.Comp.RiderKnockdownTime, refresh: true);
        return true;
    }
}
