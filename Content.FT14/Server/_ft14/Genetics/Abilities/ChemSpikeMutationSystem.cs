// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ft14.Actions;
using Content.Shared.Actions.Components; // #Cythisiax Added
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Actions;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared._ft14.Genetics.Abilities;
using Content.Shared._ft14.Genetics.Mutations;
using Content.Shared.Body.Components; // #Cythisiax Added - Wizden namespace
using Content.Shared.Body.Systems; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Abilities;

public sealed partial class ChemSpikeMutationSystem : EntitySystem
{
    [Dependency] private MutationSystem _mutation = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedProjectileSystem _projectile = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<ChemSpikeMutationComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ChemTransferActionComponent, ChemTransferActionEvent>(OnTransfer);
        SubscribeLocalEvent<ChemTransferProjectileComponent, EmbedEvent>(OnProjectileEmbed);
        SubscribeLocalEvent<ChemTransferProjectileComponent, EmbedDetachEvent>(OnProjectileDetach); // #Cythisiax Edited - Wizden EmbedDetachEvent
        SubscribeLocalEvent<ChemTransferProjectileComponent, ComponentShutdown>(OnProjectileShutdown);
    }

    private void OnShutdown(Entity<ChemSpikeMutationComponent> ent, ref ComponentShutdown args)
        => QueueDel(ent.Comp.ActionEntity);

    private void OnTransfer(Entity<ChemTransferActionComponent> ent, ref ChemTransferActionEvent args)
    {
        if (CompOrNull<ActionComponent>(ent)?.Container is not {} mutation || // #Cythisiax Edited - Wizden ActionComponent
            !TryComp<ChemSpikeMutationComponent>(mutation, out var comp) ||
            comp.Target is not {} target)
            return;

        // #Cythisiax Edited - Wizden merged the chemical stream into blood; FlushChemicals takes the non-blood
        // reagents (capped per reagent rather than in total, a small change from the fork).
        if (HasComp<BloodstreamComponent>(args.Performer))
        {
            var removed = _blood.FlushChemicals(args.Performer, comp.MaxQuantity);
            if (removed is null || removed.Volume == 0)
            {
                // No chems in your blood: warn and keep the transfer available instead of
                // wasting it. Deliberately leaving Handled false - that's what consumes
                // charges and starts the cooldown in PerformAction, so setting it here would
                // quietly burn the use the day this action gains a useDelay.
                _popup.PopupEntity(Loc.GetString("MutationChemSpike-no-chems"), args.Performer, args.Performer);
                return;
            }
            _blood.TryAddToBloodstream(target, removed); // #Cythisiax Edited - Wizden name
        }

        args.Handled = true;
        if (comp.Projectile is {} projectile && TryComp<EmbeddableProjectileComponent>(projectile, out var embed))
            _projectile.EmbedDetach(projectile, embed, args.Performer); // #Cythisiax Edited - Wizden name
        SetMutationTarget((mutation, comp), null, null);
    }

    private void OnProjectileEmbed(Entity<ChemTransferProjectileComponent> ent, ref EmbedEvent args)
    {
        if (HasComp<BloodstreamComponent>(args.Embedded))
            SetProjectileTarget(ent, args.Embedded);
    }

    private void OnProjectileDetach(Entity<ChemTransferProjectileComponent> ent, ref EmbedDetachEvent args)
        => SetProjectileTarget(ent, null);

    private void OnProjectileShutdown(Entity<ChemTransferProjectileComponent> ent, ref ComponentShutdown args)
        => SetProjectileTarget(ent, null);

    private void SetProjectileTarget(EntityUid uid, EntityUid? target)
    {
        if (CompOrNull<ActionProjectileComponent>(uid)?.Container is not {} mutation)
            return;
        SetMutationTarget(mutation, target, uid);
    }

    private void SetMutationTarget(Entity<ChemSpikeMutationComponent?> ent, EntityUid? target, EntityUid? proj = null)
    {
        if (!Resolve(ent, ref ent.Comp) ||
            (ent.Comp.Target == target && ent.Comp.Projectile == proj) ||
            _mutation.GetMutationTarget(ent.Owner) is not {} user)
            return;

        ent.Comp.Target = target;
        ent.Comp.Projectile = proj;
        if (target != null)
            _actions.AddAction(user, ref ent.Comp.ActionEntity, ent.Comp.Action, ent.Owner);
        else
            _actions.RemoveAction(user, ent.Comp.ActionEntity);

        var key = target != null ? "set" : "reset";
        _popup.PopupEntity(Loc.GetString("MutationChemSpike-target-" + key), user, user);
    }
}
