// #Cythisiax Added - ported from fork Content.Server/Stack/StackSystem.cs (custom split verb and message handling)
// Cherry-pick space-station-14#32938 courtesy of Ilya246
using Content.Server.Stack;
using Content.Shared._ft14.Stacks;
using Content.Shared.Stacks;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;

namespace Content.Server._ft14.Stacks;

/// <summary>
/// Adds the "custom amount" split verb and applies the amount the player typed into the split window.
/// The StackComponent alternative-verb handler already lives in SharedStackSystem, so this verb is added
/// through a broadcast GetVerbsEvent subscription rather than a second StackComponent subscription.
/// </summary>
public sealed partial class StackCustomSplitSystem : EntitySystem
{
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GetVerbsEvent<AlternativeVerb>>(OnGetAlternativeVerbs);
        SubscribeLocalEvent<StackComponent, StackCustomSplitAmountMessage>(OnCustomSplitMessage);
    }

    private void OnGetAlternativeVerbs(GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        if (!TryComp<StackComponent>(args.Target, out var stack) || stack.Count == 1)
            return;

        if (!_ui.HasUi(args.Target, StackCustomSplitUiKey.Key))
            return;

        var uid = args.Target;
        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("comp-stack-split-custom"),
            Category = VerbCategory.Split,
            Act = () => _ui.OpenUi(uid, StackCustomSplitUiKey.Key, user),
            // Sits above the default amounts and halve verb, as in the fork.
            Priority = 1,
        });
    }

    private void OnCustomSplitMessage(Entity<StackComponent> ent, ref StackCustomSplitAmountMessage message)
    {
        // digital ghosts shouldn't be allowed to split stacks
        if (message.Actor is not { Valid: true } user)
            return;

        _stack.UserSplit(ent, user, message.Amount);
    }
}
