// #Misfits Change /Add:/ Prevent self-unbuckling from selected strap entities.
using Content.Shared.Buckle.Components;
using Content.Shared.Popups;

namespace Content.Shared._ft14.Buckle;

public sealed partial class NoSelfUnbuckleSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NoSelfUnbuckleComponent, UnstrapAttemptEvent>(OnUnstrapAttempt);
    }

    private void OnUnstrapAttempt(Entity<NoSelfUnbuckleComponent> ent, ref UnstrapAttemptEvent args)
    {
        if (args.User == null || args.User != args.Buckle.Owner)
            return;

        args.Cancelled = true;

        if (args.Popup)
        {
            // #Misfits TODO: Convert to private chat message — requires server-side event handler
            // since PopupClient is shared/client-predicted and IChatManager is server-only.
            _popup.PopupClient(Loc.GetString(ent.Comp.Popup), ent, args.User.Value);
        }
    }
}