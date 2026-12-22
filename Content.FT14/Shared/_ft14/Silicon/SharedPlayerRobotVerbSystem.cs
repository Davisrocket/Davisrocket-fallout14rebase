using Content.Shared.Item.ItemToggle;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Verbs;

namespace Content.Shared._ft14.Silicon;

/// <summary>
/// Hides the activate and deactivate right-click verbs on player robots.
/// The item toggle system adds those verbs to every robot chassis, so this takes them back off.
/// </summary>
public sealed partial class SharedPlayerRobotVerbSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        // #Cythisiax Added - has to run after the item toggle system or its verb is added too late to remove
        SubscribeLocalEvent<BorgChassisComponent, GetVerbsEvent<ActivationVerb>>(OnGetActivationVerbs, after: [typeof(ItemToggleSystem)]);
    }

    private void OnGetActivationVerbs(EntityUid uid, BorgChassisComponent component, ref GetVerbsEvent<ActivationVerb> args)
    {
        // #Cythisiax Added - player robots are the ones with the item pickup blocker, NPC robots keep the verbs
        if (!HasComp<ItemPickupBlockerComponent>(uid))
            return;

        var activate = Loc.GetString("item-toggle-activate");
        var deactivate = Loc.GetString("item-toggle-deactivate");

        args.Verbs.RemoveWhere(verb => verb.Text == activate || verb.Text == deactivate);
    }
}
