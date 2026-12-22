using Content.Shared._ft14.Special;
using Content.Shared._ft14.Vehicles;
using Content.Shared.Buckle.Components;
using Robust.Shared.Physics.Components;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    /// <summary>
    /// Speed below which riding doesn't hurt aim.
    /// </summary>
    private const float SteadyRidingSpeed = 1f;

    /// <summary>
    /// Radians of extra spread for every tile per second above that.
    /// </summary>
    private const float RidingSpreadPerSpeed = 0.04f;

    /// <summary>
    /// Extra shot angle for firing off a moving motorbike. Perception makes it smaller.
    /// </summary>
    private Angle GetMotorbikeSpread(EntityUid? user)
    {
        if (!TryComp<BuckleComponent>(user, out var buckle) ||
            !HasComp<MotorbikeComponent>(buckle.BuckledTo) ||
            !TryComp<PhysicsComponent>(buckle.BuckledTo, out var physics))
            return Angle.Zero;

        var speed = physics.LinearVelocity.Length() - SteadyRidingSpeed;
        if (speed <= 0f)
            return Angle.Zero;

        var tuning = _special.GetTuning();
        var perception = _special.GetEffective(user.Value, SpecialStat.Perception);
        var fraction = (perception - SpecialProfile.Minimum) / (float) (SpecialProfile.Maximum - SpecialProfile.Minimum);
        var multiplier = MathHelper.Lerp(tuning.PerceptionVehicleSpreadMultiplierLow,
            tuning.PerceptionVehicleSpreadMultiplierHigh,
            fraction);

        return new Angle(Random.NextFloat(-1f, 1f) * speed * RidingSpreadPerSpeed * multiplier);
    }
}
