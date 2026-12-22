// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Edited - rewritten on Wizden's EntityEffectSystem / EntityConditionSystem pattern.
// Effects Wizden already ships (PlaySound, nested effects, whitelist condition...) were removed from
// the fork; convert.py maps the fork YAML onto them. Only fork-only effects live here.

using System.Linq;
using System.Numerics;
using Content.Shared._ft14.Genetics.Mutations;
using Content.Shared.CombatMode;
using Content.Shared.Dataset;
using Content.Shared.EntityConditions;
using Content.Shared.EntityEffects;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Random.Helpers;
using Content.Shared.Sprite;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Timing;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Content.Shared.Weapons.Melee;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._ft14.EntityEffects;

/// <summary>Applies an effect to whoever this mutation entity is attached to.</summary>
public sealed partial class RelayMutated : EntityEffectBase<RelayMutated>
{
    [DataField("effect", required: true)] public EntityEffect ChildEffect = default!;
}

public sealed partial class RelayMutatedEffectSystem : EntityEffectSystem<MutationComponent, RelayMutated>
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    protected override void Effect(Entity<MutationComponent> ent, ref EntityEffectEvent<RelayMutated> args)
    {
        if (ent.Comp.Target is { } target)
            _effects.TryApplyEffect(target, args.Effect.ChildEffect, args.Scale, args.User);
    }
}

[DataDefinition]
public partial record struct WeightedEffect
{
    [DataField("effect", required: true)] public EntityEffect ChildEffect = default!;
    [DataField] public float Weight = 1f;
}

/// <summary>Picks one child effect by weight and applies it.</summary>
public sealed partial class WeightedRandomEffect : EntityEffectBase<WeightedRandomEffect>
{
    [DataField(required: true)] public List<WeightedEffect> Children = [];
}

public sealed partial class WeightedRandomEffectSystem : EntityEffectSystem<TransformComponent, WeightedRandomEffect>
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<WeightedRandomEffect> args)
    {
        var children = args.Effect.Children;
        var total = children.Sum(child => Math.Max(0f, child.Weight));
        if (total <= 0f)
            return;

        var roll = _random.NextFloat() * total;
        foreach (var child in children)
        {
            roll -= Math.Max(0f, child.Weight);
            if (roll > 0f)
                continue;
            _effects.TryApplyEffect(ent, child.ChildEffect, args.Scale, args.User);
            return;
        }
    }
}

public sealed partial class StartUseDelay : EntityEffectBase<StartUseDelay>
{
    [DataField] public string DelayId = UseDelaySystem.DefaultId;
}

public sealed partial class StartUseDelayEffectSystem : EntityEffectSystem<UseDelayComponent, StartUseDelay>
{
    [Dependency] private UseDelaySystem _delay = default!;

    protected override void Effect(Entity<UseDelayComponent> ent, ref EntityEffectEvent<StartUseDelay> args)
    {
        _delay.TryResetDelay((ent, ent.Comp), id: args.Effect.DelayId);
    }
}

/// <summary>Drops everything the target holds.</summary>
public sealed partial class DropItems : EntityEffectBase<DropItems>;

public sealed partial class DropItemsEffectSystem : EntityEffectSystem<HandsComponent, DropItems>
{
    [Dependency] private SharedHandsSystem _hands = default!;

    protected override void Effect(Entity<HandsComponent> ent, ref EntityEffectEvent<DropItems> args)
    {
        foreach (var item in _hands.EnumerateHeld((ent, ent.Comp)).ToArray())
            _hands.TryDrop((ent, ent.Comp), item, checkActionBlocker: false);
    }
}

/// <summary>Drops one random held item and applies <see cref="Effects"/> to it.</summary>
public sealed partial class DropRandomItem : EntityEffectBase<DropRandomItem>
{
    [DataField] public EntityEffect[] Effects = [];
}

public sealed partial class DropRandomItemEffectSystem : EntityEffectSystem<HandsComponent, DropRandomItem>
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Effect(Entity<HandsComponent> ent, ref EntityEffectEvent<DropRandomItem> args)
    {
        var items = _hands.EnumerateHeld((ent, ent.Comp)).ToArray();
        if (items.Length == 0)
            return;

        var item = _random.Pick(items);
        if (_hands.TryDrop((ent, ent.Comp), item, checkActionBlocker: false))
            _effects.TryApplyEffects(item, args.Effect.Effects, args.Scale, args.User);
    }
}

/// <summary>Makes the target hit itself with what it holds (or its own attack).</summary>
public sealed partial class AttackSelf : EntityEffectBase<AttackSelf>
{
    [DataField] public bool UseHeld = true;
}

public sealed partial class AttackSelfEffectSystem : EntityEffectSystem<CombatModeComponent, AttackSelf>
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;

    protected override void Effect(Entity<CombatModeComponent> ent, ref EntityEffectEvent<AttackSelf> args)
    {
        var weapon = args.Effect.UseHeld ? _hands.GetActiveItemOrSelf(ent.Owner) : ent.Owner;
        if (!TryComp<MeleeWeaponComponent>(weapon, out var melee))
            return;

        var wasOn = ent.Comp.IsInCombatMode;
        _combat.SetInCombatMode(ent, true, ent.Comp);
        _melee.AttemptLightAttack(ent, weapon, melee, ent);
        _combat.SetInCombatMode(ent, wasOn, ent.Comp);
    }
}

/// <summary>Placeholder kept for data compatibility; the fork never implemented it either.</summary>
public sealed partial class AttackOthers : EntityEffectBase<AttackOthers>
{
    [DataField] public bool UseHeld = true;
}

public sealed partial class AttackOthersEffectSystem : EntityEffectSystem<TransformComponent, AttackOthers>
{
    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<AttackOthers> args) { }
}

public sealed partial class ThrowRandomly : EntityEffectBase<ThrowRandomly>
{
    [DataField] public float Speed = 10f;
}

public sealed partial class ThrowRandomlyEffectSystem : EntityEffectSystem<TransformComponent, ThrowRandomly>
{
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<ThrowRandomly> args)
    {
        _throwing.TryThrow(ent, _random.NextAngle().ToVec(), args.Effect.Speed, ent);
    }
}

public sealed partial class SetStanding : EntityEffectBase<SetStanding>
{
    [DataField] public bool Standing = true;
    [DataField] public bool Force;
}

public sealed partial class SetStandingEffectSystem : EntityEffectSystem<StandingStateComponent, SetStanding>
{
    [Dependency] private StandingStateSystem _standing = default!;

    protected override void Effect(Entity<StandingStateComponent> ent, ref EntityEffectEvent<SetStanding> args)
    {
        if (args.Effect.Standing)
            _standing.Stand(ent, ent.Comp, force: args.Effect.Force);
        else
            _standing.Down(ent, force: args.Effect.Force, standingState: ent.Comp);
    }
}

/// <summary>Multiplies the target's sprite scale (Wizden ScaleVisuals).</summary>
public sealed partial class Scale : EntityEffectBase<Scale>
{
    [DataField(required: true)] public Vector2 Multiplier;
}

public sealed partial class ScaleEffectSystem : EntityEffectSystem<TransformComponent, Scale>
{
    [Dependency] private SharedScaleVisualsSystem _scale = default!;

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<Scale> args)
    {
        _scale.SetSpriteScale(ent, Vector2.Multiply(_scale.GetSpriteScale(ent), args.Effect.Multiplier));
    }
}

/// <summary>
/// Kept for data compatibility. On the fork, Scale already rescaled fixtures, and this was a no-op;
/// Wizden's ScaleVisuals only scales the sprite, so fixture scaling is a follow-up if it matters.
/// </summary>
public sealed partial class ScaleFixtures : EntityEffectBase<ScaleFixtures>
{
    [DataField(required: true)] public float Multiplier;
}

public sealed partial class ScaleFixturesEffectSystem : EntityEffectSystem<TransformComponent, ScaleFixtures>
{
    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<ScaleFixtures> args) { }
}

/// <summary>Makes the target say a random line from a dataset (handled server side).</summary>
public sealed partial class Speak : EntityEffectBase<Speak>
{
    [DataField(required: true)] public ProtoId<LocalizedDatasetPrototype> Id;
    [DataField] public LocId? Prefix;
    [DataField] public bool HideChat;
    [DataField] public LocId GuidebookText = "entity-effect-guidebook-speak";
}

public sealed partial class SpeakEffectSystem : EntityEffectSystem<TransformComponent, Speak>
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<Speak> args)
    {
        var text = _random.Pick(_proto.Index(args.Effect.Id));
        if (args.Effect.Prefix is { } prefix)
            text = Loc.GetString(prefix) + text;
        RaiseLocalEvent(ent, new GeneticsSpeakEffectEvent(text, args.Effect.HideChat));
    }
}

public sealed partial class GeneticsSpeakEffectEvent(string message, bool hideChat) : EntityEventArgs
{
    public readonly string Message = message;
    public readonly bool HideChat = hideChat;
}

/// <summary>Applies an effect to nearby entities that have a component (and pass the filters).</summary>
public sealed partial class RelayNearby : EntityEffectBase<RelayNearby>
{
    [DataField("effect", required: true)] public EntityEffect ChildEffect = default!;
    [DataField(required: true)] public string CompName = string.Empty;
    [DataField] public float Range = 5f;
    [DataField] public EntityWhitelist? Whitelist;
    [DataField] public EntityWhitelist? Blacklist;
}

public sealed partial class RelayNearbyEffectSystem : EntityEffectSystem<TransformComponent, RelayNearby>
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<RelayNearby> args)
    {
        var effect = args.Effect;
        var compType = Factory.GetRegistration(effect.CompName).Type;
        foreach (var found in _lookup.GetEntitiesInRange(ent, effect.Range))
        {
            if (found == ent.Owner
                || !_whitelist.IsWhitelistPassOrNull(effect.Whitelist, found)
                || !_whitelist.IsWhitelistFailOrNull(effect.Blacklist, found)
                || !HasComp(found, compType))
                continue;
            _effects.TryApplyEffect(found, effect.ChildEffect, args.Scale, args.User);
        }
    }
}

// Conditions. Inverted comes from Wizden's EntityCondition base.

public sealed partial class HoldingItemCondition : EntityConditionBase<HoldingItemCondition>
{
    public override string EntityConditionGuidebookText(IPrototypeManager prototype) => string.Empty;
}

public sealed partial class HoldingItemConditionSystem : EntityConditionSystem<HandsComponent, HoldingItemCondition>
{
    [Dependency] private SharedHandsSystem _hands = default!;

    protected override void Condition(Entity<HandsComponent> ent, ref EntityConditionEvent<HoldingItemCondition> args)
    {
        args.Result = _hands.EnumerateHeld((ent, ent.Comp)).Any();
    }
}

public sealed partial class InContainerCondition : EntityConditionBase<InContainerCondition>
{
    public override string EntityConditionGuidebookText(IPrototypeManager prototype) => string.Empty;
}

public sealed partial class InContainerConditionSystem : EntityConditionSystem<TransformComponent, InContainerCondition>
{
    [Dependency] private SharedContainerSystem _container = default!;

    protected override void Condition(Entity<TransformComponent> ent, ref EntityConditionEvent<InContainerCondition> args)
    {
        args.Result = _container.TryGetContainingContainer((ent, ent.Comp, null), out _);
    }
}

public sealed partial class StandingCondition : EntityConditionBase<StandingCondition>
{
    public override string EntityConditionGuidebookText(IPrototypeManager prototype) => string.Empty;
}

public sealed partial class StandingConditionSystem : EntityConditionSystem<StandingStateComponent, StandingCondition>
{
    protected override void Condition(Entity<StandingStateComponent> ent, ref EntityConditionEvent<StandingCondition> args)
    {
        args.Result = ent.Comp.Standing;
    }
}

public sealed partial class UseDelayCondition : EntityConditionBase<UseDelayCondition>
{
    [DataField] public string DelayId = UseDelaySystem.DefaultId;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype) => string.Empty;
}

public sealed partial class UseDelayConditionSystem : EntityConditionSystem<UseDelayComponent, UseDelayCondition>
{
    [Dependency] private UseDelaySystem _delay = default!;

    protected override void Condition(Entity<UseDelayComponent> ent, ref EntityConditionEvent<UseDelayCondition> args)
    {
        args.Result = !_delay.IsDelayed((ent, ent.Comp), args.Condition.DelayId);
    }
}
