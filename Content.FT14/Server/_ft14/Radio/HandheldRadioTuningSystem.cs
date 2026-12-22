using Content.Server.Radio.EntitySystems;
using Content.Shared._ft14.Radio;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;

namespace Content.Server._ft14.Radio;

/// <summary>
/// The handheld radio window: microphone, speaker and frequency.
/// </summary>
public sealed partial class HandheldRadioTuningSystem : EntitySystem
{
    [Dependency] private RadioDeviceSystem _radioDevice = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandheldRadioTuningComponent, BeforeActivatableUIOpenEvent>(OnBeforeOpen);
        SubscribeLocalEvent<HandheldRadioTuningComponent, ToggleHandheldRadioMicMessage>(OnToggleMic);
        SubscribeLocalEvent<HandheldRadioTuningComponent, ToggleHandheldRadioSpeakerMessage>(OnToggleSpeaker);
        SubscribeLocalEvent<HandheldRadioTuningComponent, SelectHandheldRadioFrequencyMessage>(OnSelectFrequency);
        SubscribeLocalEvent<RadioReceiveAttemptEvent>(OnReceiveAttempt);
    }

    private void OnBeforeOpen(Entity<HandheldRadioTuningComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateUi(ent);
    }

    private void OnToggleMic(Entity<HandheldRadioTuningComponent> ent, ref ToggleHandheldRadioMicMessage args)
    {
        _radioDevice.SetMicrophoneEnabled(ent.Owner, args.Actor, args.Enabled, true);
        UpdateUi(ent);
    }

    private void OnToggleSpeaker(Entity<HandheldRadioTuningComponent> ent, ref ToggleHandheldRadioSpeakerMessage args)
    {
        _radioDevice.SetSpeakerEnabled(ent.Owner, args.Actor, args.Enabled, true);
        UpdateUi(ent);
    }

    private void OnSelectFrequency(Entity<HandheldRadioTuningComponent> ent, ref SelectHandheldRadioFrequencyMessage args)
    {
        if (args.Frequency >= ent.Comp.MinFrequency && args.Frequency <= ent.Comp.MaxFrequency)
        {
            ent.Comp.Frequency = args.Frequency;
            Dirty(ent);
        }

        // Also puts the real frequency back in the window when the one typed in was out of range.
        UpdateUi(ent);
    }

    private void OnReceiveAttempt(ref RadioReceiveAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        // Ghosts hear every frequency.
        if (TryComp<ActiveRadioComponent>(args.RadioReceiver, out var receiver) && receiver.ReceiveAllChannels)
            return;

        if (GetFrequency(args.RadioSource, args.Channel) != GetFrequency(args.RadioReceiver, args.Channel))
            args.Cancelled = true;
    }

    private int GetFrequency(EntityUid radio, RadioChannelPrototype channel)
    {
        return CompOrNull<HandheldRadioTuningComponent>(radio)?.Frequency ?? channel.Frequency.FrequencyId;
    }

    private void UpdateUi(Entity<HandheldRadioTuningComponent> ent)
    {
        if (!TryComp<RadioMicrophoneComponent>(ent, out var microphone))
            return;

        var speaker = CompOrNull<RadioSpeakerComponent>(ent)?.Enabled ?? false;
        var frequency = GetFrequency(ent, ProtoMan.Index(microphone.BroadcastChannel));
        _ui.SetUiState(ent.Owner, HandheldRadioUiKey.Key, new HandheldRadioBoundUIState(microphone.Enabled, speaker, frequency));
    }
}
