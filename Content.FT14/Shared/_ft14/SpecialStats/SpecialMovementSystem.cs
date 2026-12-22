using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared.Movement.Systems;

namespace Content.Shared._ft14.SpecialStats;

/// <summary>
/// Applies Agility as a small movement speed modifier.
/// </summary>
public sealed partial class SpecialMovementSystem : EntitySystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpecialComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    private void OnRefreshSpeed(Entity<SpecialComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var tuning = _special.GetTuning();
        var modifier = _special.GetCurvedEffectModifier(
            ent.Owner,
            SpecialStat.Agility,
            tuning.AgilityMovementSpeedMultiplierPerPoint,
            ent.Comp);
        var multiplier = MathF.Max(0.1f, 1f + modifier);

        args.ModifySpeed(multiplier, multiplier);
    }
}
