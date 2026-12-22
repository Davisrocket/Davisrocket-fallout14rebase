using Content.Shared._ft14.Barks;
using Content.Shared._ft14.CorvaxVars;
using Content.Shared.Chat;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Barks;

/// <summary>
/// The system responsible for the sound transmission for each subscriber
/// </summary>
public sealed partial class BarkSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;

    // #Cythisiax Added - Wizden ContentAudioSystem has no bark multiplier, fork value was 3
    public const float BarksMultiplier = 3f;

    private const float MinimalVolume = -10f;
    private const float WhisperFade = 4f;

    public override void Initialize()
    {
        SubscribeNetworkEvent<PlayBarkEvent>(OnPlayBark);
    }

    public void RequestPreviewBark(string barkVoiceId)
    {
        RaiseNetworkEvent(new RequestPreviewBarkEvent(barkVoiceId));
    }

    private void OnPlayBark(PlayBarkEvent ev)
    {
        var sourceEntity = GetEntity(ev.SourceUid);
        if (!Exists(sourceEntity) || TerminatingOrDeleted(sourceEntity))
            return;

        if (_player.LocalEntity is { } local && Exists(local))
        {
            var sourceTransform = Transform(sourceEntity);
            var playerTransform = Transform(local);

            if (sourceTransform.Coordinates.TryDistance(EntityManager, playerTransform.Coordinates, out var distance) &&
                distance > SharedChatSystem.VoiceRange)
                return;
        }

        var userVolume = _cfg.GetCVar(CorvaxVars.BarksVolume);
        var baseVolume = SharedAudioSystem.GainToVolume(userVolume * BarksMultiplier);

        var volume = MinimalVolume + baseVolume;
        if (ev.Obfuscated)
            volume -= WhisperFade;

        var audioParams = new AudioParams
        {
            Volume = volume,
            Variation = 0.125f
        };

        var messageLength = ev.Message.Length;
        var totalDuration = messageLength * 0.05f;
        var soundInterval = 0.15f / ev.PlaybackSpeed;

        var soundCount = (int) (totalDuration / soundInterval);
        soundCount = Math.Max(soundCount, 1);

        var soundSpecifier = new SoundPathSpecifier(ev.SoundPath);

        for (var i = 0; i < soundCount; i++)
        {
            Timer.Spawn(TimeSpan.FromSeconds(i * soundInterval), () =>
            {
                if (!Exists(sourceEntity) || TerminatingOrDeleted(sourceEntity))
                    return;

                _audio.PlayEntity(soundSpecifier, Filter.Local(), sourceEntity, false, audioParams);
            });
        }
    }
}
