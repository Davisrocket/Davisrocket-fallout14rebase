// #Cythisiax Added - SpecialStatBoostEffect moved out of Content.FT14/Server/_ft14/EntityEffects/Effects/SpecialStatBoostEffect.cs: reagent prototypes are shared, so the client
// must be able to deserialize the effect; its system stays on the server.

using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.EntityEffects.Effects;

/// <summary>
/// Applies a temporary SPECIAL stat boost to the target entity for each tick of reagent
/// metabolism. Non-zero boost fields produce in-game effects via <see cref="DrugSpecialBoostSystem"/>.
/// <para>
/// Set <see cref="StatusLifetime"/> to control how long the boost lingers after the last
/// metabolism tick (i.e. the "grace window" once the reagent amount hits zero).
/// </para>
/// </summary>
public sealed partial class SpecialStatBoostEffect : EntityEffectBase<SpecialStatBoostEffect>
{
    [DataField] public int StrengthBoost;
    [DataField] public int PerceptionBoost;
    [DataField] public int EnduranceBoost;
    [DataField] public int CharismaBoost;
    [DataField] public int AgilityBoost;
    [DataField] public int IntelligenceBoost;
    [DataField] public int LuckBoost;

    /// <summary>
    /// Seconds the boost persists after the last metabolism tick.
    /// Default: 4 s gives enough headroom for all standard metabolism rates.
    /// </summary>
    [DataField]
    public float StatusLifetime = 4f;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        var parts = new List<string>();
        if (StrengthBoost     != 0) parts.Add($"STR +{StrengthBoost}");
        if (PerceptionBoost   != 0) parts.Add($"PER +{PerceptionBoost}");
        if (EnduranceBoost    != 0) parts.Add($"END +{EnduranceBoost}");
        if (CharismaBoost     != 0) parts.Add($"CHA +{CharismaBoost}");
        if (AgilityBoost      != 0) parts.Add($"AGI +{AgilityBoost}");
        if (IntelligenceBoost != 0) parts.Add($"INT +{IntelligenceBoost}");
        if (LuckBoost         != 0) parts.Add($"LCK +{LuckBoost}");
        return parts.Count > 0 ? string.Join(", ", parts) : null;
    }
}
