// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Edited - ported onto Wizden's body system (nubody) for the F14 port.

using Content.Server.Polymorph.Systems;
using Content.Shared.Body; // #Cythisiax Edited - nubody instead of EE SharedBodySystem
using Content.Shared.Popups;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Throwing;
using Content.Shared._ft14.Actions;
using Content.Shared._ft14.EntityEffects;
using Robust.Shared.Containers;

namespace Content.Server._ft14.Genetics.Abilities;

public sealed partial class ShootOrganActionSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StutteringSystem _stutter = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ShootOrganActionComponent, ShootOrganActionEvent>(OnAction);
    }

    private void OnAction(Entity<ShootOrganActionComponent> ent, ref ShootOrganActionEvent args)
    {
        args.Handled = true;
        // #Cythisiax Edited - nubody: find the organ by category in the body container and take it out
        EntityUid? organ = TryComp<BodyComponent>(args.Performer, out var body)
            ? GeneticsOrganHelpers.FindOrgan(_body, (args.Performer, body), ent.Comp.Organ)
            : null;

        // Removal is kept separate from the polymorph so a failed polymorph can't leave the
        // detached organ orphaned in the world while we fall through to the fallback.
        EntityUid? projectile = null;
        if (organ is not null
            && _container.TryGetContainingContainer(organ.Value, out var container)
            && _container.Remove(organ.Value, container))
        {
            if (_polymorph.PolymorphEntity(organ.Value, ent.Comp.Polymorph) is {} polymorphed)
                projectile = polymorphed;
            else
                QueueDel(organ.Value); // polymorph failed, don't leave the organ lying around
        }

        if (projectile is null && ent.Comp.Fallback is {} fallback)
        {
            // most bodies in this fork have no tongue organ slot, so grow a fresh spike
            // instead of failing with "you don't have a tongue".
            projectile = Spawn(fallback, Transform(args.Performer).Coordinates);
        }

        if (projectile is not {} spike)
        {
            _popup.PopupEntity(Loc.GetString("MutationTongueSpike-popup-no-organ", ("organ", ent.Comp.Organ)), args.Performer, args.Performer);
            return;
        }

        var projectileComp = EnsureComp<ActionProjectileComponent>(spike);
        projectileComp.Container = args.Action.Comp.Container;
        Dirty(spike, projectileComp);
        _throwing.TryThrow(spike, args.Target, user: args.Performer, playSound: false);

        // the tongue has to regrow: can't speak right until it's back
        if (ent.Comp.RegrowTime > TimeSpan.Zero)
        {
            _stutter.DoStutter(args.Performer, ent.Comp.RegrowTime, refresh: true);
            _popup.PopupEntity(Loc.GetString("MutationTongueSpike-popup-regrowing"), args.Performer, args.Performer);
        }
    }
}
