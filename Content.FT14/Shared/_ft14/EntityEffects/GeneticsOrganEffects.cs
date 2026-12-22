// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - genetics organ effects rebuilt on Wizden's body system (nubody). The fork's EE versions
// (RelayBodyParts, RelayRandomPart, DetachOrgan, AddOrganSlot, RemoveOrganSlot, MoveOrgan, RegenerateOrgan,
// HasOrganSlot) worked on EE body parts with slots. Nubody has no parts or slots: every organ, limbs included,
// sits in the body's one container with an organ category, and organs hang off each other through
// ParentOrgan/ChildOrgan relations. convert.py rewrites the fork YAML onto the effects below.

using System.Linq;
using Content.Shared.Body;
using Content.Shared.EntityConditions;
using Content.Shared.EntityEffects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._ft14.EntityEffects;

/// <summary>Applies effects to every organ of the target body in the given categories.</summary>
public sealed partial class RelayOrgans : EntityEffectBase<RelayOrgans>
{
    [DataField(required: true)] public List<ProtoId<OrganCategoryPrototype>> Categories = new();
    [DataField(required: true)] public EntityEffect[] Effects = [];
}

public sealed partial class RelayOrgansEffectSystem : EntityEffectSystem<BodyComponent, RelayOrgans>
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    protected override void Effect(Entity<BodyComponent> ent, ref EntityEffectEvent<RelayOrgans> args)
    {
        var categories = args.Effect.Categories;
        // copy first: effects such as DetachOrgan change the container we are walking
        var organs = _body.EnumerateOrgans<OrganComponent>((ent, ent.Comp))
            .Where(o => o.Comp1.Category is { } cat && categories.Contains(cat))
            .Select(o => o.Owner)
            .ToList();
        foreach (var organ in organs)
        {
            foreach (var effect in args.Effect.Effects)
                _effects.TryApplyEffect(organ, effect, args.Scale, args.User);
        }
    }
}

/// <summary>Applies an effect to one random organ of the target body in the given categories.</summary>
public sealed partial class RelayRandomOrgan : EntityEffectBase<RelayRandomOrgan>
{
    [DataField(required: true)] public List<ProtoId<OrganCategoryPrototype>> Categories = new();
    [DataField("effect", required: true)] public EntityEffect ChildEffect = default!;
    /// <summary>Applied to the body when it has no organ in those categories.</summary>
    [DataField] public EntityEffect? FailEffect;
}

public sealed partial class RelayRandomOrganEffectSystem : EntityEffectSystem<BodyComponent, RelayRandomOrgan>
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Effect(Entity<BodyComponent> ent, ref EntityEffectEvent<RelayRandomOrgan> args)
    {
        var categories = args.Effect.Categories;
        var organs = _body.EnumerateOrgans<OrganComponent>((ent, ent.Comp))
            .Where(o => o.Comp1.Category is { } cat && categories.Contains(cat))
            .Select(o => o.Owner)
            .ToList();
        if (organs.Count == 0)
        {
            if (args.Effect.FailEffect is { } fail)
                _effects.TryApplyEffect(ent, fail, args.Scale, args.User);
            return;
        }
        _effects.TryApplyEffect(_random.Pick(organs), args.Effect.ChildEffect, args.Scale, args.User);
    }
}

/// <summary>
/// Detaches the target organ from its body, with its child organs (a head takes its brain and eyes along).
/// Wizden's <see cref="DetachableOrganSystem"/> drops it as a severed body part.
/// </summary>
public sealed partial class DetachOrgan : EntityEffectBase<DetachOrgan>;

public sealed partial class DetachOrganEffectSystem : EntityEffectSystem<OrganComponent, DetachOrgan>
{
    [Dependency] private DetachableOrganSystem _detachable = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    protected override void Effect(Entity<OrganComponent> ent, ref EntityEffectEvent<DetachOrgan> args)
    {
        if (ent.Comp.Body == null)
            return;
        if (HasComp<DetachableOrganComponent>(ent))
        {
            _detachable.Detach(ent.Owner);
            return;
        }
        // internal organs have no severed-part body: just drop them out of the body
        if (_container.TryGetContainingContainer(ent.Owner, out var container))
            _container.Remove(ent.Owner, container);
    }
}

/// <summary>
/// Grows the organ of a category back from the body's <see cref="InitialBodyComponent"/> if the body lacks one,
/// and hangs it off the organ the initial body relates it to.
/// </summary>
public sealed partial class RegenerateOrgan : EntityEffectBase<RegenerateOrgan>
{
    [DataField(required: true)] public ProtoId<OrganCategoryPrototype> Category;
}

public sealed partial class RegenerateOrganEffectSystem : EntityEffectSystem<BodyComponent, RegenerateOrgan>
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private OrganRelationSystem _relation = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    protected override void Effect(Entity<BodyComponent> ent, ref EntityEffectEvent<RegenerateOrgan> args)
    {
        var category = args.Effect.Category;
        if (!TryComp<InitialBodyComponent>(ent, out var initial))
            return;
        // read through a local: the access analyzer only allows reads of InitialBodyComponent
        var initialOrgans = initial.Organs;
        if (!initialOrgans.TryGetValue(category, out var proto)
            || GeneticsOrganHelpers.FindOrgan(_body, ent, category) != null
            || !_container.TryGetContainer(ent, BodyComponent.ContainerID, out var container))
            return;

        var organ = Spawn(proto.Id, Transform(ent).Coordinates);
        if (!_container.Insert(organ, container, force: true))
        {
            Del(organ);
            return;
        }

        var relationships = initial.Relationships;
        if (relationships == null)
            return;
        foreach (var (parentCategory, children) in relationships)
        {
            if (children.Contains(category)
                && GeneticsOrganHelpers.FindOrgan(_body, ent, parentCategory) is { } parent
                && HasComp<ParentOrganComponent>(parent)
                && HasComp<ChildOrganComponent>(organ))
                _relation.Relate(parent, organ);
            else if (parentCategory == category && HasComp<ParentOrganComponent>(organ))
            {
                // re-adopt orphans that belong under the regrown organ (a new head takes the brain back)
                foreach (var childCategory in children)
                {
                    if (GeneticsOrganHelpers.FindOrgan(_body, ent, childCategory) is { } child
                        && TryComp<ChildOrganComponent>(child, out var childComp)
                        && childComp.Parent == null)
                        _relation.Relate(organ, (child, childComp));
                }
            }
        }
    }
}

/// <summary>
/// Moves an organ under another organ of the same body: the brain into the torso when the head goes,
/// back into the head when it grows back. Under Torso it is left without a parent if the torso cannot adopt it.
/// </summary>
public sealed partial class MoveOrgan : EntityEffectBase<MoveOrgan>
{
    [DataField(required: true)] public ProtoId<OrganCategoryPrototype> Organ;
    [DataField(required: true)] public ProtoId<OrganCategoryPrototype> Dest;
}

public sealed partial class MoveOrganEffectSystem : EntityEffectSystem<BodyComponent, MoveOrgan>
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private OrganRelationSystem _relation = default!;

    protected override void Effect(Entity<BodyComponent> ent, ref EntityEffectEvent<MoveOrgan> args)
    {
        if (GeneticsOrganHelpers.FindOrgan(_body, ent, args.Effect.Organ) is not { } organ
            || !TryComp<ChildOrganComponent>(organ, out var child))
            return;
        _relation.Orphan((organ, child));
        if (GeneticsOrganHelpers.FindOrgan(_body, ent, args.Effect.Dest) is { } dest
            && TryComp<ParentOrganComponent>(dest, out var parent))
            _relation.Relate((dest, parent), (organ, child));
    }
}

/// <summary>
/// True when the body has an organ of <see cref="Organ"/>'s category; with <see cref="Parent"/>, only when that
/// organ hangs off an organ of that category (Torso also matches an organ with no parent, the body's root).
/// </summary>
public sealed partial class HasOrganCondition : EntityConditionBase<HasOrganCondition>
{
    [DataField(required: true)] public ProtoId<OrganCategoryPrototype> Organ;
    [DataField] public ProtoId<OrganCategoryPrototype>? Parent;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype) => string.Empty;
}

public sealed partial class HasOrganConditionSystem : EntityConditionSystem<BodyComponent, HasOrganCondition>
{
    [Dependency] private BodySystem _body = default!;

    protected override void Condition(Entity<BodyComponent> ent, ref EntityConditionEvent<HasOrganCondition> args)
    {
        var cond = args.Condition;
        if (GeneticsOrganHelpers.FindOrgan(_body, ent, cond.Organ) is not { } organ)
        {
            args.Result = false;
            return;
        }
        if (cond.Parent is not { } wanted)
        {
            args.Result = true;
            return;
        }
        var parent = CompOrNull<ChildOrganComponent>(organ)?.Parent;
        var parentCategory = parent is { } p ? CompOrNull<OrganComponent>(p)?.Category : null;
        args.Result = parentCategory == wanted || parent == null && wanted == "Torso";
    }
}

public static partial class GeneticsOrganHelpers
{
    public static EntityUid? FindOrgan(BodySystem body, Entity<BodyComponent> ent, ProtoId<OrganCategoryPrototype> category)
    {
        foreach (var organ in body.EnumerateOrgans<OrganComponent>((ent, ent.Comp)))
        {
            if (organ.Comp1.Category == category)
                return organ.Owner;
        }
        return null;
    }
}
