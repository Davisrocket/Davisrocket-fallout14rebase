// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - the port's language system.

using System.Linq;
using System.Text;
using Content.Shared.Actions;
using Content.Shared.GameTicking;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Language;

/// <summary>
///     Works out what each entity speaks and understands, and how a message in one language reads to a listener.
///     An entity with no <see cref="LanguageKnowledgeComponent"/> speaks and understands Universal, so Wizden's own
///     mobs and machines are never cut off.
/// </summary>
public abstract partial class SharedLanguageSystem : EntitySystem
{
    public static readonly ProtoId<LanguagePrototype> Universal = "Universal";
    public static readonly EntProtoId MenuAction = "ActionLanguageMenu";

    [Dependency] protected IPrototypeManager Proto = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private GameTicker _ticker = default!;

    private readonly StringBuilder _builder = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LanguageKnowledgeComponent, MapInitEvent>((uid, _, _) => Refresh(uid));
        SubscribeLocalEvent<LanguageKnowledgeComponent, ComponentRemove>((uid, _, _) => Refresh(uid));
        SubscribeLocalEvent<UniversalLanguageSpeakerComponent, MapInitEvent>((uid, _, _) => Refresh(uid));
        SubscribeLocalEvent<UniversalLanguageSpeakerComponent, ComponentRemove>((uid, _, _) => Refresh(uid));

        SubscribeLocalEvent<LanguageGrantComponent, GotEquippedEvent>((_, _, args) => Refresh(args.EquipTarget));
        SubscribeLocalEvent<LanguageGrantComponent, GotUnequippedEvent>((_, _, args) => Refresh(args.EquipTarget));
        SubscribeLocalEvent<LanguageGrantComponent, GotEquippedHandEvent>((_, _, args) => Refresh(args.User));
        SubscribeLocalEvent<LanguageGrantComponent, GotUnequippedHandEvent>((_, _, args) => Refresh(args.User));
        SubscribeLocalEvent<LanguageGrantComponent, StatusEffectAppliedEvent>((_, _, args) => Refresh(args.Target));
        SubscribeLocalEvent<LanguageGrantComponent, StatusEffectRemovedEvent>((_, _, args) => Refresh(args.Target));

        SubscribeNetworkEvent<LanguageSelectMessage>(OnSelectMessage);
    }

    #region Knowledge

    /// <summary>Recomputes what <paramref name="uid"/> speaks and understands. Server-authoritative.</summary>
    public void Refresh(EntityUid uid)
    {
        if (_net.IsClient || TerminatingOrDeleted(uid))
            return;

        var ev = new DetermineLanguagesEvent();
        var universal = TryComp<UniversalLanguageSpeakerComponent>(uid, out var uni) && uni.Enabled;

        if (TryComp<LanguageKnowledgeComponent>(uid, out var knowledge) && knowledge.LifeStage <= ComponentLifeStage.Running)
        {
            AddAll(ev.Spoken, knowledge.Speaks);
            AddAll(ev.Understood, knowledge.Understands);
        }
        else
        {
            AddAll(ev.Spoken, [Universal]);
        }

        foreach (var grant in Grants(uid))
        {
            AddAll(ev.Spoken, grant.Speaks);
            AddAll(ev.Understood, grant.Understands);
        }

        if (universal)
            AddAll(ev.Spoken, [Universal]);

        RaiseLocalEvent(uid, ref ev);

        // Speaking a language means understanding it.
        AddAll(ev.Understood, ev.Spoken);

        // Nothing beyond the implicit Universal: drop the speaker so the entity stays barrier-free.
        if (!universal && knowledge == null && ev.Spoken.Count == 1 && ev.Understood.Count == 1)
        {
            if (TryComp<LanguageSpeakerComponent>(uid, out var stale))
            {
                _actions.RemoveAction(uid, stale.MenuAction);
                RemComp(uid, stale);
            }
            return;
        }

        var speaker = EnsureComp<LanguageSpeakerComponent>(uid);
        speaker.Spoken = ev.Spoken;
        speaker.Understood = ev.Understood;
        if (speaker.CurrentLanguage is not { } current || !speaker.Spoken.Contains(current))
            speaker.CurrentLanguage = speaker.Spoken.FirstOrDefault(Universal);

        // The picker only makes sense with a choice.
        if (speaker.Spoken.Count > 1)
            _actions.AddAction(uid, ref speaker.MenuAction, MenuAction);
        else
            _actions.RemoveAction(uid, speaker.MenuAction);

        Dirty(uid, speaker);
        var changed = new LanguagesChangedEvent();
        RaiseLocalEvent(uid, ref changed);
    }

    private IEnumerable<LanguageGrantComponent> Grants(EntityUid uid)
    {
        foreach (var item in _inventory.GetHandOrInventoryEntities(uid, SlotFlags.WITHOUT_POCKET))
        {
            if (!TryComp<LanguageGrantComponent>(item, out var grant))
                continue;
            if (!grant.WorksInHand && _hands.IsHolding(uid, item))
                continue;
            yield return grant;
        }

        if (_status.TryEffectsWithComp<LanguageGrantComponent>(uid, out var effects))
        {
            foreach (var effect in effects)
                yield return effect.Comp1;
        }
    }

    private static void AddAll<T>(List<T> into, IEnumerable<T> from)
    {
        foreach (var item in from)
        {
            if (!into.Contains(item))
                into.Add(item);
        }
    }

    private static void AddAll<T>(HashSet<T> into, IEnumerable<T> from)
    {
        into.UnionWith(from);
    }

    /// <summary>Gives <paramref name="uid"/> a language for good (admin command, trait, book...).</summary>
    public void AddLanguage(EntityUid uid, ProtoId<LanguagePrototype> language, bool speak = true, bool understand = true)
    {
        // A first language on a barrier-free entity keeps the Universal it had implicitly.
        if (!EnsureComp<LanguageKnowledgeComponent>(uid, out var knowledge))
        {
            knowledge.Speaks.Add(Universal);
            knowledge.Understands.Add(Universal);
        }
        if (speak && !knowledge.Speaks.Contains(language))
            knowledge.Speaks.Add(language);
        if (understand && !knowledge.Understands.Contains(language))
            knowledge.Understands.Add(language);
        Dirty(uid, knowledge);
        Refresh(uid);
    }

    public void RemoveLanguage(EntityUid uid, ProtoId<LanguagePrototype> language, bool speak = true, bool understand = true)
    {
        if (!TryComp<LanguageKnowledgeComponent>(uid, out var knowledge))
            return;
        if (speak)
            knowledge.Speaks.Remove(language);
        if (understand)
            knowledge.Understands.Remove(language);
        Dirty(uid, knowledge);
        Refresh(uid);
    }

    public bool CanSpeak(EntityUid uid, ProtoId<LanguagePrototype> language)
    {
        return TryComp<LanguageSpeakerComponent>(uid, out var speaker)
            ? speaker.Spoken.Contains(language)
            : language == Universal;
    }

    /// <summary>True for Universal, for listeners with no languages at all, and for universal speakers.</summary>
    public bool CanUnderstand(EntityUid uid, ProtoId<LanguagePrototype> language)
    {
        if (language == Universal)
            return true;
        if (TryComp<UniversalLanguageSpeakerComponent>(uid, out var uni) && uni.Enabled)
            return true;
        return !TryComp<LanguageSpeakerComponent>(uid, out var speaker) || speaker.Understood.Contains(language);
    }

    /// <summary>The language <paramref name="uid"/> currently speaks in.</summary>
    public ProtoId<LanguagePrototype> GetCurrentLanguage(EntityUid uid)
    {
        return TryComp<LanguageSpeakerComponent>(uid, out var speaker) && speaker.CurrentLanguage is { } current
            ? current
            : Universal;
    }

    public void SetLanguage(EntityUid uid, ProtoId<LanguagePrototype> language)
    {
        if (!TryComp<LanguageSpeakerComponent>(uid, out var speaker)
            || !speaker.Spoken.Contains(language)
            || speaker.CurrentLanguage == language)
            return;

        speaker.CurrentLanguage = language;
        Dirty(uid, speaker);
        var changed = new LanguagesChangedEvent();
        RaiseLocalEvent(uid, ref changed);
    }

    /// <summary>The language of what <paramref name="uid"/> is saying, or would say now.</summary>
    public virtual ProtoId<LanguagePrototype> GetSpeakingLanguage(EntityUid uid) => GetCurrentLanguage(uid);

    /// <summary>False while <paramref name="uid"/> is using a language that needs no voice (sign language).</summary>
    public bool SpeakingRequiresSpeech(EntityUid uid)
    {
        return !Proto.TryIndex(GetSpeakingLanguage(uid), out var language) || language.Speech.RequireSpeech;
    }

    private void OnSelectMessage(LanguageSelectMessage msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is { } uid && Proto.HasIndex<LanguagePrototype>(msg.Language))
            SetLanguage(uid, msg.Language);
    }

    #endregion

    #region Translation

    /// <summary>Seed mixed into every obfuscation, so garbling changes from round to round.</summary>
    private int RoundSeed => _ticker.RoundId;

    /// <summary>
    ///     How much of <paramref name="language"/> the listener follows: 1 understood, 0 not at all, in between
    ///     through a related language's <see cref="LanguagePrototype.Intelligibility"/>.
    /// </summary>
    public float Comprehension(EntityUid listener, LanguagePrototype language)
    {
        if (CanUnderstand(listener, language.ID))
            return 1f;

        var best = 0f;
        foreach (var (other, share) in language.Intelligibility)
        {
            if (share > best && CanUnderstand(listener, other))
                best = share;
        }
        return Math.Clamp(best, 0f, 1f);
    }

    /// <summary>What <paramref name="listener"/> makes of <paramref name="message"/> spoken in <paramref name="language"/>.</summary>
    public string Translate(string message, LanguagePrototype language, EntityUid listener)
    {
        return Translate(message, language, Comprehension(listener, language));
    }

    /// <summary>The message as heard with a comprehension share (0-1). Deterministic per round and language.</summary>
    public string Translate(string message, LanguagePrototype language, float comprehension)
    {
        if (comprehension >= 1f)
            return message;

        var seed = unchecked(RoundSeed * 127 + ObfuscationMethod.Hash(language.ID, 17));
        _builder.Clear();

        if (comprehension <= 0f)
        {
            language.Obfuscation.Obfuscate(_builder, message, seed);
            return _builder.ToString();
        }

        // Partial: each word gets through or not by its own hash, so the same words always get through.
        var threshold = (uint) (comprehension * 1000);
        var start = 0;
        for (var i = 0; i <= message.Length; i++)
        {
            var end = i == message.Length;
            var ch = end ? '\0' : message[i];
            if (!end && !char.IsWhiteSpace(ch) && !ObfuscationMethod.IsPunctuation(ch))
                continue;

            if (i > start)
            {
                var word = message.Substring(start, i - start);
                var hash = unchecked((uint) ObfuscationMethod.Hash(word, seed) * 2654435761u);
                if (hash % 1000 < threshold)
                    _builder.Append(word);
                else
                    language.Obfuscation.Obfuscate(_builder, word, seed);
            }

            if (!end)
                _builder.Append(ch);
            start = i + 1;
        }

        return _builder.ToString();
    }

    #endregion
}
