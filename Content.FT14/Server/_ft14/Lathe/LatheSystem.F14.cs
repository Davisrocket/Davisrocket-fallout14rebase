using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared._ft14.Talents.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.Lathe;

public sealed partial class LatheSystem
{
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedSpecialSystem _special = default!;

    /// <summary>
    /// Notes who last queued a recipe, so their stats apply when it is printed.
    /// </summary>
    private void F14RememberCrafter(EntityUid lathe, LatheRecipePrototype recipe, EntityUid? actor)
    {
        var crafters = EnsureComp<LatheCraftersComponent>(lathe).Crafters;
        if (actor is { } crafter)
            crafters[recipe.ID] = crafter;
        else
            crafters.Remove(recipe.ID);
    }

    /// <summary>
    /// Production time after the crafter's Intelligence and the Swift Learner talent.
    /// </summary>
    private TimeSpan F14GetCrafterTime(EntityUid lathe, LatheRecipePrototype recipe, TimeSpan baseTime)
    {
        if (baseTime <= TimeSpan.Zero
            || !TryComp<LatheCraftersComponent>(lathe, out var comp)
            || !comp.Crafters.TryGetValue(recipe.ID, out var crafter)
            || !HasComp<SpecialComponent>(crafter))
            return baseTime;

        var intelligence = _special.GetEffective(crafter, SpecialStat.Intelligence);
        var delta = SharedSpecialSystem.GetCurvedEffectDelta(intelligence);
        var multiplier = 1f - delta * _special.GetTuning().IntelligenceLatheTimeMultiplierPerPoint;

        if (HasComp<TraitSwiftLearnerComponent>(crafter))
            multiplier *= 0.90f;

        return baseTime * MathF.Max(0.1f, multiplier);
    }
}
