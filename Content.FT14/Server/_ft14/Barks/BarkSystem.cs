using Content.Server.Chat.Systems;
using Content.Shared._ft14.Barks;
using Content.Shared._ft14.Barks.Components; // #Cythisiax Fixed - missing using
using Content.Shared._ft14.CorvaxVars;
using Content.Shared.Chat;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ft14.Barks;

/// <summary>
/// Handles barks for entities.
/// </summary>
public sealed partial class BarkSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private Content.Server._ft14.Language.LanguageSystem _language = default!; // #Cythisiax Added

    public override void Initialize()
    {
        SubscribeLocalEvent<SpeechSynthesisComponent, EntitySpokeEvent>(OnEntitySpoke);

        SubscribeNetworkEvent<RequestPreviewBarkEvent>(OnRequestPreviewBark);
    }

    private void OnEntitySpoke(EntityUid uid, SpeechSynthesisComponent comp, EntitySpokeEvent args)
    {
        // #Cythisiax Edited - Wizden EntitySpokeEvent has no IsWhisper, a whisper carries an obfuscated message
        if (comp.VoicePrototypeId is not { } voiceId ||
            !_prototypeManager.TryIndex(voiceId, out var barkProto) ||
            barkProto.SoundFiles.Count == 0 ||
            !_configurationManager.GetCVar(CorvaxVars.BarksEnabled))
            return;

        // #Cythisiax Fixed - signing makes no voice sound
        if (!_language.SpeakingRequiresSpeech(uid))
            return;

        var sourceEntity = GetNetEntity(uid);
        var soundPath = _random.Pick(barkProto.SoundFiles);
        var isWhisper = args.ObfuscatedMessage != null;

        // #Cythisiax Edited - only send to clients that can see the speaker, the client range check stays as a second filter
        RaiseNetworkEvent(
            new PlayBarkEvent(soundPath, sourceEntity, args.Message, comp.PlaybackSpeed, isWhisper),
            Filter.Pvs(uid));
    }

    private void OnRequestPreviewBark(RequestPreviewBarkEvent ev, EntitySessionEventArgs args)
    {
        if (string.IsNullOrEmpty(ev.BarkVoiceId) ||
            !_prototypeManager.TryIndex<BarkPrototype>(ev.BarkVoiceId, out var barkProto) ||
            barkProto.SoundFiles.Count == 0 ||
            !_configurationManager.GetCVar(CorvaxVars.BarksEnabled))
            return;

        var soundPath = _random.Pick(barkProto.SoundFiles);
        var soundSpecifier = new SoundPathSpecifier(soundPath);

        var audioParams = new AudioParams
        {
            Pitch = 1.0f,
            Volume = 4f,
            Variation = 0.125f
        };

        _audio.PlayGlobal(soundSpecifier, args.SenderSession, audioParams);
    }
}
