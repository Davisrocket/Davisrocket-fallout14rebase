// #Cythisiax Added - ported from fork Content.Shared/_Goobstation/StationRadio/Components/ (command dictionaries) to typed Wizden device network payloads
using Content.Shared.DeviceLinking.Payloads;
using Content.Shared.DeviceNetwork;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;

namespace Content.Shared._ft14.StationRadio.Components;

// Vinyl -> Server payloads. Sent through the vinyl's device link port, so the server receives them wrapped in SignalPayload<T>.

/// <summary>
/// Starts playing a song on the station radio network. Fork command: station_radio_play_audio.
/// </summary>
public partial record struct StationRadioPlayAudioPayload : ISignalNetworkPayload
{
    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public float Playback;
}

/// <summary>
/// Stops the song on the station radio network. Fork command: station_radio_stop_audio.
/// </summary>
public partial record struct StationRadioStopAudioPayload : ISignalNetworkPayload;

/// <summary>
/// Sets the audio state of the station radio network. Fork command: station_radio_set_audio_state.
/// </summary>
public partial record struct StationRadioSetAudioStatePayload : ISignalNetworkPayload
{
    [DataField]
    public AudioState State;
}

// Receiver -> Server request. Fork command: station_radio_request_audio.

/// <summary>
/// Asks the station radio server for the currently playing song and its playback position.
/// </summary>
public partial record struct StationRadioAudioRequestPayload : INetworkPayload;
