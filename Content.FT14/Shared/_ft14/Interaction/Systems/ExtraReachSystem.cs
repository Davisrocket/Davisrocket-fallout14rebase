// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Interaction;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._ft14.Interaction;

public sealed partial class ExtraReachSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    private const float TOLERANCE = 0.1f;

    public override void Initialize()
    {
        base.Initialize();

        // run before TK so it can use the extra reach for its check
        SubscribeLocalEvent<ExtraReachComponent, InRangeOverrideEvent>(OnRangeOverride);
        SubscribeLocalEvent<RangeBypassOverrideComponent, InRangeOverrideEvent>(OnRangeBypass);
        SubscribeLocalEvent<AccessByParentComponent, InRangeOverrideEvent>(OnParentAccessRange);
    }

    private void OnRangeBypass(Entity<RangeBypassOverrideComponent> ent, ref InRangeOverrideEvent args)
    {
        if (args.Handled)
            return;

        args.InRange = ent.Comp.Override;
        args.Handled = args.InRange;
    }

    private void OnParentAccessRange(Entity<AccessByParentComponent> ent, ref InRangeOverrideEvent args)
    {
        if (args.Handled)
            return;

        // #Cythisiax Edited - Wizden's InRangeOverrideEvent carries no Range, so use the standard interaction range;
        // also bail when TryGetDistance fails (distance stays 0 and would count as in range)
        if (!_physics.TryGetDistance(ent.Owner, args.User, out var distance))
            return;

        // tolerance because of floating point error
        args.InRange = distance <= SharedInteractionSystem.InteractionRange + TOLERANCE;
        args.Handled = args.InRange;
    }

    private void OnRangeOverride(Entity<ExtraReachComponent> ent, ref InRangeOverrideEvent args)
    {
        var userXform = Transform(args.User);
        var targetXform = Transform(args.Target);
        if (userXform.MapUid != targetXform.MapUid)
            return;

        var userPos = _transform.GetMapCoordinates(args.User, userXform).Position;
        var targetPos = _transform.GetMapCoordinates(args.Target, targetXform).Position;
        var range = SharedInteractionSystem.InteractionRange + ent.Comp.Bonus;
        args.Handled = true;
        args.InRange = (userPos - targetPos).LengthSquared() <= range * range;
    }
}
