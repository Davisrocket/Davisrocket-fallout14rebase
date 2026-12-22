// #Cythisiax Added - ported from fork Content.Server/_Misfits/Medical/ResuscitationSystem.cs (trimmed to what smelling salts uses: CanResuscitate / TryResuscitate / SendAttemptEmote)
using Content.Server.Chat.Systems;
using Content.Server.EUI;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Rejuvenate; // #Cythisiax Added - Mercy of the Loa
using Robust.Shared.Player;
using Robust.Shared.Timing; // #Cythisiax Added - decline cooldown for the revive prompt

namespace Content.Server._ft14.Medical;

public sealed partial class ResuscitationSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EuiManager _euiManager = default!;
    [Dependency] private SharedRottingSystem _rotting = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!; // #Cythisiax Added - decline cooldown

    // #Cythisiax Added - bodies whose player is being asked right now, so repeat CPR or zaps don't spam the question
    private readonly HashSet<EntityUid> _awaitingAnswer = new();

    // #Cythisiax Added - bodies whose player just said no, so they aren't asked again every few seconds
    private readonly Dictionary<EntityUid, TimeSpan> _declinedUntil = new();
    private static readonly TimeSpan DeclineCooldown = TimeSpan.FromSeconds(60);

    public void SendAttemptEmote(EntityUid target, EntityUid item)
    {
        _chat.TrySendInGameICMessage(target,
            Loc.GetString("resuscitation-attempt-emote", ("item", Name(item))),
            InGameICChatType.Emote,
            hideChat: false,
            hideLog: true,
            ignoreActionBlocker: true);
    }

    public bool CanResuscitate(EntityUid target, bool targetCanBeAlive = false, bool canReviveCrit = true, MobStateComponent? mobState = null)
    {
        if (!Resolve(target, ref mobState, false))
            return false;

        if (!targetCanBeAlive && _mobState.IsAlive(target, mobState))
            return false;

        if (!targetCanBeAlive && !canReviveCrit && _mobState.IsCritical(target, mobState))
            return false;

        return true;
    }

    public ResuscitationResult TryResuscitate(
        EntityUid source,
        EntityUid target,
        EntityUid user,
        DamageSpecifier reviveHeal,
        string? reviveDoKey = null,
        MobStateComponent? mobState = null,
        MobThresholdsComponent? thresholds = null)
    {
        if (!Resolve(target, ref mobState, ref thresholds, false))
            return default;

        if (_rotting.IsRotten(target))
            return new ResuscitationResult(false, true, false, false);

        // Only dead targets are subject to the consent flow.
        if (!_mobState.IsDead(target, mobState))
            return new ResuscitationResult(false, false, false, false);

        // Look up the ghost's session.
        ICommonSession? session = null;
        MindComponent? mindComp = null;
        if (_mind.TryGetMind(target, out _, out var mind)
            && mind.UserId is { } userId
            && _player.TryGetSessionById(userId, out var playerSession))
        {
            session = playerSession;
            mindComp = mind;
        }

        // No active session (SSD / disconnected) -> cannot consent, do not revive.
        if (session == null || mindComp == null)
            return new ResuscitationResult(false, false, false, false);

        // Mind still attached to the body -> revive directly.
        if (mindComp.CurrentEntity == target)
        {
            var revivedNow = PerformRevive(source, target, user, reviveHeal, reviveDoKey, mobState, thresholds);
            return new ResuscitationResult(revivedNow, false, true, false);
        }

        // #Cythisiax Added - don't re-ask while a question is open or right after a no (repeat CPR or zaps)
        if (_awaitingAnswer.Contains(target)
            || _declinedUntil.TryGetValue(target, out var declinedUntil) && _timing.CurTime < declinedUntil)
            return new ResuscitationResult(false, false, true, true);

        // Mind is ghosted -> ask first. Heal + state change only run if the player accepts.
        _awaitingAnswer.Add(target);
        var sourceCopy = source;
        var targetCopy = target;
        var userCopy = user;
        var healCopy = reviveHeal;
        var keyCopy = reviveDoKey;
        _euiManager.OpenEui(new ResuscitationReturnToBodyEui(mindComp, _mind, _player, () =>
        {
            // Re-validate at acceptance time; the target may have been deleted, rotted or revived meanwhile.
            if (Deleted(targetCopy) || _rotting.IsRotten(targetCopy))
                return;
            if (!TryComp<MobStateComponent>(targetCopy, out var ms) ||
                !TryComp<MobThresholdsComponent>(targetCopy, out var th))
                return;
            if (!_mobState.IsDead(targetCopy, ms))
                return;

            PerformRevive(sourceCopy, targetCopy, userCopy, healCopy, keyCopy, ms, th);
        }, accepted => OnPromptClosed(targetCopy, accepted)), session);

        return new ResuscitationResult(false, false, true, true);
    }

    // #Cythisiax Added - ported from the fork: the one place a dead body that's already been healed enough comes back to life.
    // Used by the cult revive rune and psychic healing, which used to flip the body alive without asking.
    // If the player is still in the body it happens right away. If they ghosted they get asked and only a yes brings it back.
    // If nobody can answer, like they disconnected or already joined in another body, the body stays dead.
    // (Wizden's own defibrillator keeps its own prompt; this is for the non-defib revives.)
    public ResuscitationResult ReviveWithConsent(EntityUid target, EntityUid? user, string? reviveDoKey = null, MindComponent? mind = null)
    {
        if (!TryComp<MobStateComponent>(target, out var mobState) || !_mobState.IsDead(target, mobState))
            return default;

        if (_rotting.IsRotten(target))
            return new ResuscitationResult(false, true, false, false);

        if (mind == null)
        {
            if (!_mind.TryGetMind(target, out _, out var found))
                return new ResuscitationResult(false, false, false, false);
            mind = found;
        }

        // Their soul has to still belong to this body and they have to be online to say yes
        if (mind.OwnedEntity != target
            || mind.UserId is not { } userId
            || !_player.TryGetSessionById(userId, out var session))
            return new ResuscitationResult(false, false, false, false);

        // Not healed enough yet, so there's nothing to ask about
        if (!HealedEnough(target))
            return new ResuscitationResult(false, false, true, false);

        if (mind.CurrentEntity == target)
            return new ResuscitationResult(BringBack(target, user, reviveDoKey, mobState), false, true, false);

        if (_awaitingAnswer.Contains(target)
            || _declinedUntil.TryGetValue(target, out var declinedUntil) && _timing.CurTime < declinedUntil)
            return new ResuscitationResult(false, false, true, true);

        _awaitingAnswer.Add(target);
        var targetCopy = target;
        _euiManager.OpenEui(new ResuscitationReturnToBodyEui(mind, _mind, _player,
            () =>
            {
                // check again, things may have changed while they were deciding
                if (Deleted(targetCopy)
                    || _rotting.IsRotten(targetCopy)
                    || !TryComp<MobStateComponent>(targetCopy, out var current)
                    || !_mobState.IsDead(targetCopy, current)
                    || !HealedEnough(targetCopy))
                    return;

                BringBack(targetCopy, user, reviveDoKey, current);
            },
            accepted => OnPromptClosed(targetCopy, accepted)), session);

        return new ResuscitationResult(false, false, true, true);
    }

    // #Cythisiax Added - the prompt is over: forget it's open, and remember a no for a minute
    private void OnPromptClosed(EntityUid target, bool accepted)
    {
        _awaitingAnswer.Remove(target);
        if (!accepted)
            _declinedUntil[target] = _timing.CurTime + DeclineCooldown;
    }

    // #Cythisiax Added - true when the body's damage is under the death line
    private bool HealedEnough(EntityUid target)
    {
        return _mobThreshold.TryGetThresholdForState(target, MobState.Dead, out var threshold)
               && TryComp<DamageableComponent>(target, out var damageable)
               && _damageable.GetTotalDamage((target, damageable)) < threshold.Value;
    }

    // #Cythisiax Added - flips the body to critical and posts the revive line
    private bool BringBack(EntityUid target, EntityUid? user, string? reviveDoKey, MobStateComponent mobState)
    {
        _mobState.ChangeMobState(target, MobState.Critical, mobState, user);

        if (!string.IsNullOrWhiteSpace(reviveDoKey))
        {
            _chat.TrySendInGameICMessage(target,
                Loc.GetString(reviveDoKey, ("target", target)),
                InGameICChatType.Emote,
                hideChat: false,
                hideLog: true,
                ignoreActionBlocker: true);
        }

        return true;
    }

    // #Cythisiax Added - ported from the fork: consent-aware full rejuvenation for the sentient deathclaws Mercy of the Loa.
    // Unlike ordinary resuscitation it ignores damage thresholds, but only for a dead, non-rotten body whose player is online.
    public ResuscitationResult TryRejuvenateWithConsent(EntityUid target, Action<bool> onCompleted)
    {
        if (!TryComp<MobStateComponent>(target, out var mobState) || !_mobState.IsDead(target, mobState))
            return default;

        if (_rotting.IsRotten(target))
            return new ResuscitationResult(false, true, false, false);

        if (!_mind.TryGetMind(target, out _, out var mind)
            || mind.UserId is not { } userId
            || !_player.TryGetSessionById(userId, out var session))
            return new ResuscitationResult(false, false, false, false);

        if (mind.CurrentEntity == target)
        {
            var success = PerformRejuvenate(target);
            onCompleted(success);
            return new ResuscitationResult(success, false, true, false);
        }

        var targetCopy = target;
        _euiManager.OpenEui(new ResuscitationReturnToBodyEui(mind, _mind, _player, () =>
        {
            if (Deleted(targetCopy)
                || _rotting.IsRotten(targetCopy)
                || !TryComp<MobStateComponent>(targetCopy, out var currentState)
                || !_mobState.IsDead(targetCopy, currentState))
            {
                onCompleted(false);
                return;
            }

            onCompleted(PerformRejuvenate(targetCopy));
        }), session);

        return new ResuscitationResult(false, false, true, true);
    }

    private bool PerformRejuvenate(EntityUid target)
    {
        RaiseLocalEvent(target, new RejuvenateEvent());
        return !Deleted(target)
            && TryComp<MobStateComponent>(target, out var state)
            && !_mobState.IsDead(target, state);
    }

    private bool PerformRevive(
        EntityUid source,
        EntityUid target,
        EntityUid user,
        DamageSpecifier reviveHeal,
        string? reviveDoKey,
        MobStateComponent mobState,
        MobThresholdsComponent thresholds)
    {
        _damageable.TryChangeDamage(target, reviveHeal, true, origin: source);

        if (!_mobThreshold.TryGetThresholdForState(target, MobState.Dead, out var threshold, thresholds) ||
            !TryComp<DamageableComponent>(target, out var damageableComponent) ||
            _damageable.GetTotalDamage((target, damageableComponent)) >= threshold.Value)
            return false;

        _mobState.ChangeMobState(target, MobState.Critical, mobState, user);

        if (!string.IsNullOrWhiteSpace(reviveDoKey))
        {
            _chat.TrySendInGameICMessage(target,
                Loc.GetString(reviveDoKey, ("target", target)),
                InGameICChatType.Emote,
                hideChat: false,
                hideLog: true,
                ignoreActionBlocker: true);
        }

        return true;
    }
}

public readonly record struct ResuscitationResult(bool Revived, bool Rotten, bool HasMindSession, bool PromptSent);
