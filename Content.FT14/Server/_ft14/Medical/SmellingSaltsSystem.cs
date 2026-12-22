// #Cythisiax Added - ported from fork Content.Server/_Misfits/Medical/SmellingSaltsSystem.cs
using Content.Server.Chat.Managers;
using Content.Shared._ft14.Medical;
using Content.Shared._ft14.Special;
using Content.Shared.Chat;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups; // #Cythisiax Added
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Enums;

namespace Content.Server._ft14.Medical;

public sealed partial class SmellingSaltsSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private ResuscitationSystem _resuscitation = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedSpecialSystem _special = default!;
    [Dependency] private SharedPopupSystem _popup = default!; // #Cythisiax Added

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SmellingSaltsComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SmellingSaltsComponent, SmellingSaltsDoAfterEvent>(OnDoAfter);
    }

    private void OnAfterInteract(EntityUid uid, SmellingSaltsComponent component, AfterInteractEvent args)
    {
        if (args.Handled || args.Target is not { } target)
            return;

        args.Handled = TryStartUse(uid, target, args.User, component);
    }

    public bool TryStartUse(EntityUid uid, EntityUid target, EntityUid user, SmellingSaltsComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return false;

        if (!_resuscitation.CanResuscitate(target, false, component.CanReviveCrit))
            return false;

        if (component.UseSound != null)
            _audio.PlayPvs(component.UseSound, uid);

        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user,
            _special.GetIntelligenceMedicalActionDelay(user, component.DoAfterDuration),
            new SmellingSaltsDoAfterEvent(),
            uid,
            target,
            uid)
        {
            BlockDuplicate = true,
            BreakOnHandChange = true,
            NeedHand = true,
            BreakOnMove = !component.AllowMovement,
        });

        if (started)
            _resuscitation.SendAttemptEmote(target, uid);

        return started;
    }

    private void OnDoAfter(EntityUid uid, SmellingSaltsComponent component, SmellingSaltsDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        if (args.Target is not { } target)
            return;

        if (!_resuscitation.CanResuscitate(target, false, component.CanReviveCrit))
            return;

        args.Handled = true;
        var result = _resuscitation.TryResuscitate(uid,
            target,
            args.User,
            component.ReviveHeal,
            "smelling-salts-revive-do");

        if (result.Rotten || !result.HasMindSession)
        {
            // Private feedback message to the user only.
            if (_playerManager.TryGetSessionByEntity(args.User, out var session)
                && session.Status == SessionStatus.InGame)
            {
                var feedbackMsg = result.Rotten
                    ? Loc.GetString("smelling-salts-rotten")
                    : Loc.GetString("smelling-salts-no-mind");
                _chatManager.ChatMessageToOne(ChatChannel.Local, feedbackMsg, feedbackMsg,
                    EntityUid.Invalid, false, session.Channel);
            }
        }

        // #Cythisiax Fixed - say why nothing happened and keep the salts when the body is still too hurt to wake up
        if (result is { Rotten: false, HasMindSession: true, Revived: false, PromptSent: false })
        {
            _popup.PopupEntity(Loc.GetString("smelling-salts-too-hurt"), target, args.User);
            return;
        }

        QueueDel(uid);
    }
}
