using Content.Server.Destructible;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Sticky.Components;
using Content.Shared.Trigger;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Demolition;

/// <summary>
/// Converts a planted C4/Hawkins detonation into guaranteed destruction of its
/// attached target, while respecting objects intentionally configured as indestructible.
/// </summary>
public sealed partial class DestroyStuckTargetOnTriggerSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private static readonly ProtoId<DamageTypePrototype> StructuralDamage = "Structural";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<DestroyStuckTargetOnTriggerComponent, TriggerEvent>(OnTriggered);
    }

    private void OnTriggered(Entity<DestroyStuckTargetOnTriggerComponent> ent, ref TriggerEvent args)
    {
        // #Cythisiax Edited - only the keys this charge detonates on (see KeysIn).
        if (args.Key != null && !ent.Comp.KeysIn.Contains(args.Key))
            return;

        // #Cythisiax Edited - Sticky is a Shared component in Wizden; DestructibleSystem.DestroyedAt resolves the
        // destructible itself (its component is Access-restricted to that system).
        if (!TryComp<StickyComponent>(ent, out var sticky) ||
            sticky.StuckTo is not { } target ||
            !HasComp<DestructibleComponent>(target))
        {
            return;
        }

        // DestroyedAt returns MaxValue when the target has no destruction/breakage
        // threshold. That is the immunity path used by Vault doors and similar objects.
        var threshold = _destructible.DestroyedAt(target);
        if (threshold == FixedPoint2.MaxValue ||
            threshold >= FixedPoint2.New(ent.Comp.MaximumDestructibleThreshold))
            return;

        var structural = _prototypes.Index(StructuralDamage);
        _damageable.TryChangeDamage(
            target,
            new DamageSpecifier(structural, threshold),
            ignoreResistances: true,
            origin: ent.Owner);
    }
}
