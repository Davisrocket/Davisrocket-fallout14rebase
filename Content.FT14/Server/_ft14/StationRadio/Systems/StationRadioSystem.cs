// #Cythisiax Added - ported from fork Content.Server/_Goobstation/StationRadio/Systems/StationRadioSystem.cs
using Content.Shared._ft14.StationRadio.Components;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.DeviceLinking.Payloads;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared.DeviceNetwork.Systems;
using Content.Shared.Power;
using Content.Shared.Radio.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server._ft14.StationRadio.Systems;

public sealed partial class StationRadioSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DeviceNetworkSystem _device = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>
    /// Servers whose frequency change was rejected and is being reverted; used to ignore the revert's own event.
    /// </summary>
    private readonly HashSet<EntityUid> _revertingServers = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationRadioServerComponent, NewLinkEvent>(OnServerNewLink);
        SubscribeLocalEvent<StationRadioServerComponent, DeviceNetworkPacketEvent<SignalPayload<StationRadioPlayAudioPayload>>>(OnServerPlayAudio);
        SubscribeLocalEvent<StationRadioServerComponent, DeviceNetworkPacketEvent<SignalPayload<StationRadioStopAudioPayload>>>(OnServerStopAudio);
        SubscribeLocalEvent<StationRadioServerComponent, DeviceNetworkPacketEvent<StationRadioAudioRequestPayload>>(OnServerAudioRequest);
        SubscribeLocalEvent<StationRadioServerComponent, DeviceReceiveFrequencyChangedEvent>(OnServerChangeFrequency);
        SubscribeLocalEvent<StationRadioServerComponent, PowerChangedEvent>(OnServerPowerChanged);
        SubscribeLocalEvent<StationRadioServerComponent, EntityTerminatingEvent>(OnServerTerminating);

        SubscribeLocalEvent<StationRadioReceiverComponent, DeviceNetworkPacketEvent<StationRadioPlayAudioPayload>>(OnReceivePlayAudio);
        SubscribeLocalEvent<StationRadioReceiverComponent, DeviceNetworkPacketEvent<StationRadioStopAudioPayload>>(OnReceiveStopAudio);
        SubscribeLocalEvent<StationRadioReceiverComponent, DeviceNetworkPacketEvent<StationRadioSetAudioStatePayload>>(OnReceiveSetAudioState);
        SubscribeLocalEvent<StationRadioReceiverComponent, DeviceReceiveFrequencyChangedEvent>(OnReceiverChangeFrequency);
        SubscribeLocalEvent<StationRadioReceiverComponent, PowerChangedEvent>(OnReceiverPowerChanged);

        // Speaker toggling: the radio speaker system adds ActiveRadioComponent when a speaker turns on and removes it when it turns off.
        SubscribeLocalEvent<ActiveRadioComponent, ComponentInit>(OnSpeakerActivated);
        SubscribeLocalEvent<ActiveRadioComponent, ComponentShutdown>(OnSpeakerDeactivated);
    }

    #region Server
    private void OnServerNewLink(Entity<StationRadioServerComponent> ent, ref NewLinkEvent args)
    {
        if (args.SourcePort != ent.Comp.MusicOutputPort)
            return;

        ent.Comp.VinylPlayer = args.Source;
    }

    private void OnServerPlayAudio(Entity<StationRadioServerComponent> ent, ref DeviceNetworkPacketEvent<SignalPayload<StationRadioPlayAudioPayload>> args)
    {
        if (!TryComp<DeviceNetworkComponent>(ent.Owner, out var network))
            return;

        var payload = args.Data.Payload;
        Broadcast(ent.Owner, network.ReceiveFrequency, ref payload);
    }

    private void OnServerStopAudio(Entity<StationRadioServerComponent> ent, ref DeviceNetworkPacketEvent<SignalPayload<StationRadioStopAudioPayload>> args)
    {
        var payload = args.Data.Payload;
        Broadcast(ent.Owner, args.Frequency, ref payload);
    }

    private void OnServerAudioRequest(Entity<StationRadioServerComponent> ent, ref DeviceNetworkPacketEvent<StationRadioAudioRequestPayload> args)
    {
        if (!TryCreateCurrentPlayPayload(ent.Comp, out var payload))
            return;

        _device.SendPacket(ent.Owner, args.SenderAddress, ref payload, args.Frequency);
    }

    private void OnServerChangeFrequency(Entity<StationRadioServerComponent> ent, ref DeviceReceiveFrequencyChangedEvent args)
    {
        // This is the revert of a rejected change below, nothing to do.
        if (_revertingServers.Contains(ent.Owner))
            return;

        if (!TryComp<DeviceNetworkComponent>(ent.Owner, out var network))
            return;

        var oldFrequency = ToFrequency(args.OldFrequency);
        var newFrequency = ToFrequency(args.NewFrequency);

        // Only one radio server may listen on a frequency. The frequency has already been applied at this point,
        // so reject the change by reverting it.
        if (newFrequency != null)
        {
            var query = EntityQueryEnumerator<StationRadioServerComponent, DeviceNetworkComponent>();
            while (query.MoveNext(out var uid, out _, out var serverNetwork))
            {
                if (uid == ent.Owner || serverNetwork.ReceiveFrequency != newFrequency)
                    continue;

                _revertingServers.Add(ent.Owner);
                _device.SetReceiveFrequency((ent.Owner, network), oldFrequency);
                _revertingServers.Remove(ent.Owner);
                return;
            }
        }

        // Tell all old listeners to stop playing
        var stop = new StationRadioStopAudioPayload();
        Broadcast(ent.Owner, oldFrequency, ref stop);

        // Tell all new listeners to start playing
        if (!TryCreateCurrentPlayPayload(ent.Comp, out var play))
            return;

        Broadcast(ent.Owner, newFrequency, ref play);
    }

    private void OnServerPowerChanged(Entity<StationRadioServerComponent> ent, ref PowerChangedEvent args)
    {
        if (!TryComp<DeviceNetworkComponent>(ent.Owner, out var network))
            return;

        if (!args.Powered)
        {
            var stop = new StationRadioStopAudioPayload();
            Broadcast(ent.Owner, network.ReceiveFrequency, ref stop);
        }
        else
        {
            if (!TryCreateCurrentPlayPayload(ent.Comp, out var play))
                return;

            Broadcast(ent.Owner, network.ReceiveFrequency, ref play);
        }
    }

    private void OnServerTerminating(Entity<StationRadioServerComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!TryComp<DeviceNetworkComponent>(ent.Owner, out var network)
            || network.ReceiveFrequency == null)
            return;

        var query = EntityQueryEnumerator<StationRadioReceiverComponent, DeviceNetworkComponent>();
        while (query.MoveNext(out _, out var receiver, out var receiverNetwork))
        {
            if (receiverNetwork.ReceiveFrequency != network.ReceiveFrequency)
                continue;

            receiver.SoundEntity = _audio.Stop(receiver.SoundEntity);
        }
    }

    #endregion

    #region Receiver

    private void OnReceivePlayAudio(Entity<StationRadioReceiverComponent> ent, ref DeviceNetworkPacketEvent<StationRadioPlayAudioPayload> args)
    {
        PlayAudio(ent, args.Data.Sound, args.Data.Playback);
    }

    private void OnReceiveStopAudio(Entity<StationRadioReceiverComponent> ent, ref DeviceNetworkPacketEvent<StationRadioStopAudioPayload> args)
    {
        ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);
    }

    private void OnReceiveSetAudioState(Entity<StationRadioReceiverComponent> ent, ref DeviceNetworkPacketEvent<StationRadioSetAudioStatePayload> args)
    {
        _audio.SetState(ent.Comp.SoundEntity, args.Data.State);
    }

    private void OnReceiverChangeFrequency(Entity<StationRadioReceiverComponent> ent, ref DeviceReceiveFrequencyChangedEvent args)
    {
        // Send a request to get currently playing music and it's playback position
        ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);
        var payload = new StationRadioAudioRequestPayload();
        Broadcast(ent.Owner, ToFrequency(args.NewFrequency), ref payload);
    }

    private void OnReceiverPowerChanged(Entity<StationRadioReceiverComponent> ent, ref PowerChangedEvent args)
    {
        if (!TryComp<DeviceNetworkComponent>(ent.Owner, out var network) || !TryComp<RadioSpeakerComponent>(ent.Owner, out var speaker))
            return;

        if (!args.Powered)
        {
            ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);
        }
        else
        {
            if (!speaker.Enabled)
                return;

            var payload = new StationRadioAudioRequestPayload();
            Broadcast(ent.Owner, network.ReceiveFrequency, ref payload);
        }
    }

    private void OnSpeakerActivated(Entity<ActiveRadioComponent> ent, ref ComponentInit args)
    {
        if (!HasComp<StationRadioReceiverComponent>(ent.Owner)
            || !TryComp<DeviceNetworkComponent>(ent.Owner, out var network))
            return;

        var payload = new StationRadioAudioRequestPayload();
        Broadcast(ent.Owner, network.ReceiveFrequency, ref payload);
    }

    private void OnSpeakerDeactivated(Entity<ActiveRadioComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<StationRadioReceiverComponent>(ent.Owner, out var receiver)
            || !HasComp<DeviceNetworkComponent>(ent.Owner))
            return;

        receiver.SoundEntity = _audio.Stop(receiver.SoundEntity);
    }

    #endregion

    private void PlayAudio(Entity<StationRadioReceiverComponent> ent, SoundSpecifier? sound, float playback = 0)
    {
        // Remove the previous audio entity if it existed
        if (ent.Comp.SoundEntity != null)
            ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);

        var audio = _audio.PlayPvs(sound,
            ent.Owner,
            ent.Comp.DefaultParams);
        if (audio != null)
            ent.Comp.SoundEntity = audio.Value.Entity;

        _audio.SetPlaybackPosition(audio, playback);
    }

    /// <summary>
    /// Builds the play payload for the song the linked vinyl player is currently playing.
    /// </summary>
    private bool TryCreateCurrentPlayPayload(StationRadioServerComponent server, out StationRadioPlayAudioPayload payload)
    {
        payload = default;
        if (server.VinylPlayer == null || !TryComp<VinylPlayerComponent>(server.VinylPlayer, out var vinyl))
            return false;

        if (vinyl.SoundEntity == null || !TryComp<AudioComponent>(vinyl.SoundEntity, out var audio))
            return false;

        payload = new StationRadioPlayAudioPayload
        {
            Sound = new SoundPathSpecifier(audio.FileName, audio.Params),
            Playback = CalculateAudioPosition(audio),
        };
        return true;
    }

    /// <summary>
    /// Sends a packet to every device on the frequency. Does nothing without a frequency.
    /// </summary>
    private void Broadcast<T>(EntityUid sender, DeviceFrequency? frequency, ref T payload) where T : INetworkPayload
    {
        if (frequency == null)
            return;

        _device.SendPacket(sender, null, ref payload, frequency);
    }

    private static DeviceFrequency? ToFrequency(uint? frequency)
    {
        return frequency is { } value ? new DeviceFrequency((ushort) value) : null;
    }

    // Why is this not exposed in the Audio API robust tools ugh
    private float CalculateAudioPosition(AudioComponent audio, float? length = null, float? position = null)
    {
        position ??= (float) ((audio.PauseTime ?? _timing.CurTime) - audio.AudioStart).TotalSeconds;
        length ??= (float) _audio.GetAudioLength(new ResolvedPathSpecifier(audio.FileName)).TotalSeconds;

        if (audio.Params.Loop)
            position %= length.Value;

        var maxOffset = Math.Max(length.Value - 0.01f, 0f);
        position = Math.Clamp(position.Value, 0f, maxOffset);

        return position.Value;
    }
}
