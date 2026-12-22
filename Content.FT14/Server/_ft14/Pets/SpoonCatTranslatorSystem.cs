// #Misfits Add - Spoon cat action for teaching targets to understand Cat.

using Content.Server._ft14.Language; // #Cythisiax Edited - was Content.Server.Language (EE)
using Content.Shared._ft14.Pets;
using Content.Shared.Actions;
using Content.Shared._ft14.Language; // #Cythisiax Edited - was Content.Shared.Language(.Components) (EE)
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Pets;

public sealed partial class SpoonCatTranslatorSystem : EntitySystem
{
    private static readonly ProtoId<LanguagePrototype> CatLanguage = "Cat";

    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<SpoonCatTranslatorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SpoonCatTranslatorComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<SpoonCatTranslatorComponent, SpoonCatTranslatorActionEvent>(OnTranslate);
    }

    private void OnMapInit(Entity<SpoonCatTranslatorComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.ActionEntity, ent.Comp.ActionId);
    }

    private void OnShutdown(Entity<SpoonCatTranslatorComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity); // #Cythisiax Edited - Wizden overload takes the performer uid
    }

    private void OnTranslate(Entity<SpoonCatTranslatorComponent> ent, ref SpoonCatTranslatorActionEvent args)
    {
        if (args.Handled)
            return;

        // #Cythisiax Edited - any mob can be taught now; barrier-free mobs keep Universal (was HasComp<LanguageSpeakerComponent>)
        if (!HasComp<Content.Shared.Mobs.Components.MobStateComponent>(args.Target))
        {
            _popup.PopupEntity(Loc.GetString("spoon-cat-translator-invalid"), args.Performer, args.Performer);
            return;
        }

        if (_language.CanUnderstand(args.Target, CatLanguage))
        {
            _popup.PopupEntity(Loc.GetString("spoon-cat-translator-already"), args.Performer, args.Performer);
            return;
        }

        _language.AddLanguage(args.Target, CatLanguage, speak: false); // #Cythisiax Edited - was addSpoken: false
        _popup.PopupEntity(Loc.GetString("spoon-cat-translator-success"), args.Target, args.Target);
        _popup.PopupEntity(Loc.GetString("spoon-cat-translator-success-user", ("target", args.Target)), args.Target, args.Performer);
        args.Handled = true;
    }
}
