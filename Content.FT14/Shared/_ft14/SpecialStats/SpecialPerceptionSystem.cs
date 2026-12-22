using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Wieldable.Components;

namespace Content.Shared._ft14.SpecialStats;

/// <summary>
/// Applies Perception to gun precision and firing cadence.
/// </summary>
public sealed partial class SpecialPerceptionSystem : EntitySystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpecialComponent, GunRefreshModifiersEvent>(OnGunRefreshModifiers);
    }

    private void OnGunRefreshModifiers(Entity<SpecialComponent> ent, ref GunRefreshModifiersEvent args)
    {
        var special = ent.Comp;
        var tuning = _special.GetTuning();

        var modifier = _special.GetCurvedEffectModifier(
            ent,
            SpecialStat.Perception,
            -tuning.PerceptionSpreadMultiplierPerPoint,
            special);

        var keepFraction = Math.Clamp(1.0 + modifier, 0.5, 2.0);

        args.MinAngle = new Angle((double) args.MinAngle * keepFraction);
        args.MaxAngle = new Angle((double) args.MaxAngle * keepFraction);
        args.AngleIncrease = new Angle((double) args.AngleIncrease * keepFraction);
        args.CameraRecoilScalar *= (float) keepFraction;

        ApplyHeavyGunHandling(ent, ref args, special);

        if (args.FireRate <= 0f)
            return;

        args.FireRate *= 1f / GetFireDelayMultiplier(ent, special);
    }

    private void ApplyHeavyGunHandling(EntityUid holder, ref GunRefreshModifiersEvent args, SpecialComponent special)
    {
        if (!HasComp<GunRequiresWieldComponent>(args.Gun.Owner) &&
            !HasComp<WieldableComponent>(args.Gun.Owner))
            return;

        var tuning = _special.GetTuning();
        var modifier = _special.GetCurvedEffectModifier(
            holder,
            SpecialStat.Perception,
            -tuning.PerceptionHeavyGunMultiplierPerPoint,
            special);
        var keepFraction = Math.Clamp(1.0 + modifier, 0.70, 1.40);

        args.MinAngle = new Angle((double) args.MinAngle * keepFraction);
        args.MaxAngle = new Angle((double) args.MaxAngle * keepFraction);
        args.AngleIncrease = new Angle((double) args.AngleIncrease * keepFraction);
        args.CameraRecoilScalar *= (float) keepFraction;
    }

    private float GetFireDelayMultiplier(EntityUid uid, SpecialComponent special)
    {
        var tuning = _special.GetTuning();
        var modifier = _special.GetCurvedEffectModifier(
            uid,
            SpecialStat.Perception,
            -tuning.PerceptionFireDelayMultiplierPerPoint,
            special);

        return MathF.Max(0.1f, 1f + modifier);
    }
}
