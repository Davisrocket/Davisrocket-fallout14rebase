using Content.Server._ft14.SpecialStats.Components;
using Content.Server._ft14.Special.Speech.Components;
using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared._ft14.SpecialStats;
using Content.Shared.Clumsy; // #Cythisiax Edited - status-effect clumsiness
using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.SpecialStats;

/// <summary>
/// Applies negative SPECIAL side effects that are represented by components.
/// </summary>
public sealed partial class SpecialPenaltySystem : EntitySystem
{
    [Dependency] private SharedSpecialSystem _special = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!; // #Cythisiax Added
    [Dependency] private ClumsyStatusEffectSystem _clumsy = default!; // #Cythisiax Added

    private const int LowCharismaThreshold = 5;
    private const int LowIntelligenceThreshold = 2;
    private const float ClumsyLuckOneChance = 0.10f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpecialChangedEvent>(OnSpecialChanged);
        SubscribeLocalEvent<SpecialStatsReadyEvent>(OnStatsReady);
        SubscribeLocalEvent<SpecialShutdownEvent>(OnSpecialShutdown);
    }

    private void OnSpecialChanged(ref SpecialChangedEvent args)
    {
        if (TryComp<SpecialComponent>(args.ChangedEntity, out var special))
            ApplyPenalties((args.ChangedEntity, special));
    }

    private void OnStatsReady(ref SpecialStatsReadyEvent args)
    {
        if (TryComp<SpecialComponent>(args.Entity, out var special))
            ApplyPenalties((args.Entity, special));
    }

    private void OnSpecialShutdown(ref SpecialShutdownEvent args)
    {
        ClearLowCharisma(args.Entity);
        ClearLowIntelligence(args.Entity);
        ClearLuckClumsy(args.Entity);
    }

    private void ApplyPenalties(Entity<SpecialComponent> ent)
    {
        var charisma = _special.GetEffective(ent.Owner, SpecialStat.Charisma, ent.Comp);
        if (charisma < LowCharismaThreshold)
            ApplyLowCharisma(ent.Owner, charisma);
        else
            ClearLowCharisma(ent.Owner);

        if (_special.GetEffective(ent.Owner, SpecialStat.Intelligence, ent.Comp) < LowIntelligenceThreshold)
            ApplyLowIntelligence(ent.Owner);
        else
            ClearLowIntelligence(ent.Owner);

        if (_special.GetEffective(ent.Owner, SpecialStat.Luck, ent.Comp) == 1)
            ApplyLuckClumsy(ent.Owner, ClumsyLuckOneChance);
        else
            ClearLuckClumsy(ent.Owner);
    }

    private void ApplyLowCharisma(EntityUid uid, int charisma)
    {
        var comp = EnsureComp<SpecialLowCharismaComponent>(uid);
        comp.Charisma = charisma;
    }

    private void ClearLowCharisma(EntityUid uid)
    {
        RemComp<SpecialLowCharismaComponent>(uid);
    }

    private void ApplyLowIntelligence(EntityUid uid)
    {
        EnsureComp<LowIntelligenceAccentComponent>(uid);
    }

    private void ClearLowIntelligence(EntityUid uid)
    {
        RemComp<LowIntelligenceAccentComponent>(uid);
    }

    // #Cythisiax Edited - Wizden clumsiness is a status effect; SPECIAL owns its own (F14StatusEffectClumsyLuck)
    private static readonly EntProtoId LuckClumsyEffect = "F14StatusEffectClumsyLuck";

    private void ApplyLuckClumsy(EntityUid uid, float chance)
    {
        if (!_statusEffects.TrySetStatusEffectDuration(uid, LuckClumsyEffect, null)
            || !_statusEffects.TryGetStatusEffect(uid, LuckClumsyEffect, out var effect))
            return;

        _clumsy.SetClumsyChance(effect.Value, chance);
        EnsureComp<SpecialAppliedClumsyComponent>(uid);
    }

    private void ClearLuckClumsy(EntityUid uid)
    {
        if (!HasComp<SpecialAppliedClumsyComponent>(uid))
            return;

        RemComp<SpecialAppliedClumsyComponent>(uid);
        _statusEffects.TryRemoveStatusEffect(uid, LuckClumsyEffect);
    }
}
