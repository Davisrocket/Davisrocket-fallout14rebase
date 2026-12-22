// #Misfits Add - Wim dog action for teaching targets to understand dog.

using Content.Server._ft14.Language; // #Cythisiax Edited - was Content.Server.Language (EE)
using Content.Shared._ft14.Pets;
using Content.Shared.Actions;
using Content.Shared._ft14.Language; // #Cythisiax Edited - was Content.Shared.Language(.Components) (EE)
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Pets;

public sealed partial class WimDogTranslatorSystem : EntitySystem
{
    private static readonly ProtoId<LanguagePrototype> N14Dog = "N14Dog";

    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<WimDogTranslatorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<WimDogTranslatorComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<WimDogTranslatorComponent, WimDogTranslatorActionEvent>(OnTranslate);
    }

    private void OnMapInit(Entity<WimDogTranslatorComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.ActionEntity, ent.Comp.ActionId);
    }

    private void OnShutdown(Entity<WimDogTranslatorComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity); // #Cythisiax Edited - Wizden overload takes the performer uid
    }

    private void OnTranslate(Entity<WimDogTranslatorComponent> ent, ref WimDogTranslatorActionEvent args)
    {
        if (args.Handled)
            return;

        // #Cythisiax Edited - any mob can be taught now; barrier-free mobs keep Universal (was HasComp<LanguageSpeakerComponent>)
        if (!HasComp<Content.Shared.Mobs.Components.MobStateComponent>(args.Target))
        {
            _popup.PopupEntity(Loc.GetString("wim-dog-translator-invalid"), args.Performer, args.Performer);
            return;
        }

        if (_language.CanUnderstand(args.Target, N14Dog))
        {
            _popup.PopupEntity(Loc.GetString("wim-dog-translator-already"), args.Performer, args.Performer);
            return;
        }

        _language.AddLanguage(args.Target, N14Dog, speak: false); // #Cythisiax Edited - was addSpoken: false
        _popup.PopupEntity(Loc.GetString("wim-dog-translator-success"), args.Target, args.Target);
        _popup.PopupEntity(Loc.GetString("wim-dog-translator-success-user", ("target", args.Target)), args.Target, args.Performer);
        args.Handled = true;
    }
}
