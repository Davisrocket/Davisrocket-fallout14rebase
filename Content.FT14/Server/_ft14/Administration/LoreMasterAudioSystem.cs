using Content.Server.Administration.Managers;
using Content.Shared._ft14.Administration;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Administration;

/// <summary>Relays authorized local audio to players around the uploading admin.</summary>
public sealed partial class LoreMasterAudioSystem : EntitySystem
{
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IGameTiming _timing = default!; // #Cythisiax Added - per-admin upload cooldown

    // #Cythisiax Added - an upload decodes on the main thread and is broadcast whole, so one per admin per interval.
    private static readonly TimeSpan UploadCooldown = TimeSpan.FromSeconds(10);
    private readonly Dictionary<NetUserId, TimeSpan> _nextUpload = new();

    private bool TryStartUpload(ICommonSession session)
    {
        var now = _timing.RealTime;
        if (_nextUpload.TryGetValue(session.UserId, out var next) && now < next)
            return false;

        _nextUpload[session.UserId] = now + UploadCooldown;
        return true;
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<UploadLoreMasterAudioEvent>(OnUploadAudio);
        SubscribeNetworkEvent<UploadGlobalAdminAudioEvent>(OnUploadGlobalAudio);
    }

    /// <summary>
    /// #Cythisiax Added - asks an admin's client to open the file picker for a global upload (the fork did this from
    /// ServerGlobalSoundSystem and a modified playglobalsound; Wizden's versions stay untouched, see UploadGlobalSoundCommand).
    /// </summary>
    public void PromptGlobalUpload(ICommonSession admin)
    {
        RaiseNetworkEvent(new PromptGlobalAdminAudioUploadEvent(), Filter.SinglePlayer(admin));
    }

    /// <summary>
    /// #Cythisiax Added - plays already decoded PCM WAV bytes for the filter at the given volume (MP3 playsound path).
    /// </summary>
    public void PlayMapWav(Filter filter, byte[] wav, float volume)
    {
        RaiseNetworkEvent(new PlayMapAdminWavEvent(wav, volume), filter);
    }

    private void OnUploadAudio(UploadLoreMasterAudioEvent upload, EntitySessionEventArgs args)
    {
        if (!_admins.HasAdminFlag(args.SenderSession, AdminFlags.Fun)
            || args.SenderSession.AttachedEntity is not { Valid: true } source
            || !ValidAudio(upload.Data, upload.Extension)
            || !TryStartUpload(args.SenderSession))
            return;

        if (!TryPrepareAudio(upload.Data, upload.Extension, true, out var data, out var extension, out _))
            return;

        RaiseNetworkEvent(new PlayLoreMasterAudioEvent(data, extension, GetNetEntity(source)),
            Filter.Empty().AddPlayersByPvs(source));
    }

    private void OnUploadGlobalAudio(UploadGlobalAdminAudioEvent upload, EntitySessionEventArgs args)
    {
        if (!_admins.HasAdminFlag(args.SenderSession, AdminFlags.Fun))
        {
            RaiseNetworkEvent(new GlobalAdminAudioUploadResultEvent(false, "Fun permission is required."),
                Filter.SinglePlayer(args.SenderSession));
            return;
        }

        if (!ValidAudio(upload.Data, upload.Extension))
        {
            RaiseNetworkEvent(new GlobalAdminAudioUploadResultEvent(false, "Invalid audio or file exceeds 20 MB."), // #Cythisiax Changed - admin audio uploads can be up to 20 MB now
                Filter.SinglePlayer(args.SenderSession));
            return;
        }

        if (!TryStartUpload(args.SenderSession))
        {
            RaiseNetworkEvent(new GlobalAdminAudioUploadResultEvent(false, "Wait a few seconds between audio uploads."),
                Filter.SinglePlayer(args.SenderSession));
            return;
        }

        if (!TryPrepareAudio(upload.Data, upload.Extension, false, out var data, out var extension, out var error))
        {
            RaiseNetworkEvent(new GlobalAdminAudioUploadResultEvent(false, error),
                Filter.SinglePlayer(args.SenderSession));
            return;
        }

        RaiseNetworkEvent(new PlayUploadedGlobalAdminAudioEvent(data, extension, 0f), // #Cythisiax Changed - full volume, it was 8 dB down and players could barely hear it
            Filter.Empty().AddAllPlayers(_players));
        RaiseNetworkEvent(new GlobalAdminAudioUploadResultEvent(true, "Audio uploaded and playing globally."),
            Filter.SinglePlayer(args.SenderSession));
    }

    private static bool ValidAudio(byte[] data, string extension)
    {
        return AdminAudioFormat.TryGetExtension(data, out var actualExtension)
            && extension == actualExtension;
    }

    private static bool TryPrepareAudio(byte[] input, string extension, bool forceMono, out byte[] data, out string format, out string error)
    {
        data = input;
        format = extension;
        error = string.Empty;
        if (extension != "mp3")
            return true;

        try
        {
            data = AdminMp3Converter.DecodeToWav(input, forceMono);
            format = "wav";
            // #Cythisiax Added - a long mp3 balloons once unpacked to wav, so stop it before it gets sent to every player
            if (data.Length > AdminAudioFormat.MaxPlaybackBytes)
            {
                error = "That MP3 is too long once unpacked, save it as an OGG instead.";
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            error = $"MP3 could not be decoded: {e.Message}";
            return false;
        }
    }
}
