// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions;
using Content.Shared.Actions.Components; // #Cythisiax Added - Wizden ActionComponent

namespace Content.Shared._ft14.Genetics.Mutations;

public sealed partial class ActionMutationSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedActionsSystem _actions = default!;

    private static readonly TimeSpan DefaultMutationUseDelay = TimeSpan.FromSeconds(30);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ActionMutationComponent, MutationAddedEvent>(OnAdded);
        SubscribeLocalEvent<ActionMutationComponent, MutationRemovedEvent>(OnRemoved);
    }

    private void OnAdded(Entity<ActionMutationComponent> ent, ref MutationAddedEvent args)
    {
        // action shitcode spawns a clientside action
        if (_net.IsClient)
            return;

        if (_actions.AddAction(args.Target.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action, container: ent.Owner))
        {
            // #Cythisiax Edited - Wizden actions API
            if (_actions.GetAction(ent.Comp.ActionEntity) is { } action && action.Comp.UseDelay == null)
                _actions.SetUseDelay(action.AsNullable(), DefaultMutationUseDelay);

            // #Cythisiax Commented - Wizden has no setter and ActionComponent is access-restricted; set checkCanInteract: false on the mutation action prototypes instead
            // _actions.SetCheckCanInteract(ent.Comp.ActionEntity, false);
        }

        Dirty(ent);
    }

    private void OnRemoved(Entity<ActionMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (ent.Comp.ActionEntity is {} action)
            _actions.RemoveProvidedAction(args.Target.Owner, ent.Owner, action);
    }

    // #Cythisiax Edited - Wizden actions API
    public Entity<ActionComponent>? GetAction(Entity<ActionMutationComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return null;

        return _actions.GetAction(ent.Comp.ActionEntity);
    }
}
