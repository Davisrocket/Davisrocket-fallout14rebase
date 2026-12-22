// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - the fork's drug reagent effects (Addicting, SuppressAddiction, OverdoseScaledDamage,
// SuppressChronicPainReagent, AmbientDrugFlavorText) rebuilt on Wizden's entity effects. EE handed effects the
// metabolizing reagent and its solution; Wizden hands them only a scale, so effects that need the reagent name it
// (`reagent:`, filled in by Tools/f14port/convert.py from the reagent they sit in) and read its amount from the
// body's bloodstream solution.

using Content.Shared._ft14.Addictions;
using Content.Shared._ft14.ChronicPain.EntitySystems;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.EntityEffects;

/// <summary>Reads how much of a reagent is in a body's bloodstream.</summary>
public static partial class DrugEffectHelpers
{
    public static FixedPoint2? BloodQuantity(SharedSolutionContainerSystem solutions, EntityUid body, ProtoId<ReagentPrototype>? reagent)
    {
        if (reagent is not { } id
            || !solutions.TryGetSolution(body, BloodstreamComponent.DefaultBloodSolutionName, out _, out var solution))
            return null;

        return solution.GetTotalPrototypeQuantity(id);
    }
}

/// <summary>
///     Applies an addiction to the entity. Duration scales with the metabolized amount.
///     Also registers per-drug withdrawal effects (damage, speed, stamina) run while withdrawal is not suppressed.
/// </summary>
public sealed partial class Addicting : EntityEffectBase<Addicting>
{
    /// <summary>Base addiction time in seconds per 1u of reagent metabolized.</summary>
    [DataField] public float Time = 5f;

    /// <summary>The addictive reagent (exposure counting, chat messages). convert.py fills it in.</summary>
    [DataField] public ProtoId<ReagentPrototype>? Reagent;

    /// <summary>Damage applied periodically while in active withdrawal.</summary>
    [DataField] public DamageSpecifier? WithdrawalDamage;

    /// <summary>Multiplicative movement speed penalty while in active withdrawal (1.0 = none).</summary>
    [DataField] public float WithdrawalSpeedPenalty = 1.0f;

    /// <summary>Stamina damage applied periodically while in active withdrawal.</summary>
    [DataField] public float WithdrawalStaminaDrain;

    /// <summary>Exposures to this drug before a full addiction is applied (1 or less: first use).</summary>
    [DataField] public int AddictionThreshold = 4;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("reagent-effect-guidebook-addicted", ("chance", Probability));
}

public sealed partial class AddictingEffectSystem : EntityEffectSystem<MobStateComponent, Addicting>
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedAddictionSystem _addiction = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    protected override void Effect(Entity<MobStateComponent> ent, ref EntityEffectEvent<Addicting> args)
    {
        var effect = args.Effect;
        var drugName = effect.Reagent is { } id && _proto.Resolve(id, out var reagent)
            ? reagent.LocalizedName
            : string.Empty;

        var addiction = _addiction.TryApplyAddiction(ent,
            effect.Time * args.Scale,
            effect.Reagent,
            drugName,
            effect.AddictionThreshold,
            DrugEffectHelpers.BloodQuantity(_solutions, ent, effect.Reagent));

        if (addiction is not { } addicted)
            return;

        // #Misfits Change /Add:/ strongest withdrawal values win on multi-drug users
        _addiction.SetWithdrawalEffects(addicted,
            effect.WithdrawalDamage,
            effect.WithdrawalSpeedPenalty,
            effect.WithdrawalStaminaDrain);
    }
}

/// <summary>Suppresses withdrawal for a time, scaled by the metabolized amount.</summary>
public sealed partial class SuppressAddiction : EntityEffectBase<SuppressAddiction>
{
    [DataField] public float Time = 30f;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("reagent-effect-guidebook-addiction-suppression", ("chance", Probability));
}

public sealed partial class SuppressAddictionEffectSystem : EntityEffectSystem<MobStateComponent, SuppressAddiction>
{
    [Dependency] private SharedAddictionSystem _addiction = default!;

    protected override void Effect(Entity<MobStateComponent> ent, ref EntityEffectEvent<SuppressAddiction> args)
    {
        _addiction.TrySuppressAddiction(ent, args.Effect.Time * args.Scale);
    }
}

/// <summary>
///     Overdose toxicity: Poison damage proportional to how far the reagent's amount in the bloodstream is
///     above <see cref="Threshold"/>.
/// </summary>
public sealed partial class OverdoseScaledDamage : EntityEffectBase<OverdoseScaledDamage>
{
    [DataField(required: true)] public float Threshold;
    [DataField(required: true)] public float DamagePerUnit;

    /// <summary>The reagent whose amount is measured. convert.py fills it in.</summary>
    [DataField(required: true)] public ProtoId<ReagentPrototype> Reagent;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("reagent-effect-guidebook-overdose-toxic", ("chance", Probability));
}

public sealed partial class OverdoseScaledDamageEffectSystem : EntityEffectSystem<DamageableComponent, OverdoseScaledDamage>
{
    private static readonly ProtoId<DamageTypePrototype> Poison = "Poison";

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    protected override void Effect(Entity<DamageableComponent> ent, ref EntityEffectEvent<OverdoseScaledDamage> args)
    {
        if (DrugEffectHelpers.BloodQuantity(_solutions, ent, args.Effect.Reagent) is not { } quantity)
            return;

        var excess = (float) quantity - args.Effect.Threshold;
        if (excess <= 0f)
            return;

        var amount = FixedPoint2.New(excess * args.Effect.DamagePerUnit);
        if (amount <= FixedPoint2.Zero)
            return;

        var damage = new DamageSpecifier();
        damage.DamageDict[Poison] = amount;
        _damageable.TryChangeDamage(ent.AsNullable(), damage, interruptsDoAfters: false);
    }
}

/// <summary>Suppresses chronic pain for a time.</summary>
public sealed partial class SuppressChronicPainReagent : EntityEffectBase<SuppressChronicPainReagent>
{
    [DataField("SuppressionTime")] public float SuppressionTime;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("reagent-effect-guidebook-suppress-chronic-pain", ("chance", Probability));
}

public sealed partial class SuppressChronicPainEffectSystem : EntityEffectSystem<MobStateComponent, SuppressChronicPainReagent>
{
    [Dependency] private SharedChronicPainSystem _pain = default!;

    protected override void Effect(Entity<MobStateComponent> ent, ref EntityEffectEvent<SuppressChronicPainReagent> args)
    {
        _pain.TrySuppressChronicPain(ent.Owner, TimeSpan.FromSeconds(args.Effect.SuppressionTime));
    }
}

/// <summary>
///     Private drug ambience line for the user, at most once per <see cref="Cooldown"/> per <see cref="CooldownId"/>.
///     The server runs it (Content.Server._ft14.DrugEffects.AmbientDrugFlavorTextEffectSystem).
/// </summary>
public sealed partial class AmbientDrugFlavorText : EntityEffectBase<AmbientDrugFlavorText>
{
    [DataField(required: true)] public List<LocId> MessageKeys = new();
    [DataField] public string CooldownId = string.Empty;
    [DataField] public float Cooldown = 15f;
}
