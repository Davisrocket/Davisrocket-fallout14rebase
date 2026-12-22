// #Cythisiax Edited - ported onto Wizden: partial system, non-readonly deps, shared Appearance/Transform systems, Dirty on the networked Active flag
using Content.Server.Chat.Systems;
using Content.Shared._ft14.Casino;
using Content.Shared.Chat;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Casino;

public sealed partial class RouletteTableSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RouletteTableComponent, ActivateInWorldEvent>(OnActivate);
    }

    private void OnActivate(EntityUid uid, RouletteTableComponent comp, ActivateInWorldEvent args) // #Cythisiax Fixed - ActivateInWorldEvent is a class event, directed handlers take (uid, comp, args)
    {
        var ent = new Entity<RouletteTableComponent>(uid, comp);
        if (args.Handled || ent.Comp.Active)
            return;

        args.Handled = true;
        ent.Comp.Active = true;
        Dirty(ent);
        UpdateAppearance(ent);

        Timer.Spawn(TimeSpan.FromSeconds(ent.Comp.SpinTime), () => FinishSpin(uid));
    }

    private void FinishSpin(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || !TryComp(uid, out RouletteTableComponent? comp))
            return;

        comp.Active = false;
        Dirty(uid, comp);
        UpdateAppearance((uid, comp));

        var number = _random.Next(0, 37);
        var color = number == 0 ? Loc.GetString("roulette-color-green") :
            _random.Prob(0.5f) ? Loc.GetString("roulette-color-red") : Loc.GetString("roulette-color-black");

        var message = Loc.GetString("roulette-result", ("number", number), ("color", color));
        var plain = FormattedMessage.RemoveMarkupPermissive(message);
        var coords = _transform.GetMapCoordinates(uid);
        var filter = Filter.Empty().AddInRange(coords, SharedChatSystem.VoiceRange);
        // #Cythisiax Edited - speaks the plain text: Wizden escapes markup in speech, so the colour tags would show up as literal text
        _chat.TrySendInGameICMessage(uid, plain, InGameICChatType.Speak, false, ignoreActionBlocker: true);
        _popup.PopupEntity(plain, uid, filter, true);
    }

    private void UpdateAppearance(Entity<RouletteTableComponent> ent)
    {
        var state = ent.Comp.Active ? RouletteTableState.On : RouletteTableState.Off;
        _appearance.SetData(ent, RouletteTableVisuals.State, state);
    }
}
