// #Cythisiax Added - ported from fork F14Pending/Server/_ft14/Silicon/SiliconInternalRadioSystem.cs
// Assaultron melee-blocker handler dropped for now: AssaultronMeleeWeaponBlockerComponent is not ported yet.
using Content.Shared._ft14.Silicon;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;

namespace Content.Server._ft14.Silicon;

public sealed class SiliconInternalRadioSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiliconInternalRadioComponent, RadioSendAttemptEvent>(OnRadioSendAttempt);
        SubscribeLocalEvent<SiliconInternalRadioComponent, RadioReceiveAttemptEvent>(OnRadioReceiveAttempt);
        SubscribeLocalEvent<SiliconInternalRadioComponent, GetDefaultRadioChannelEvent>(OnGetDefaultRadioChannel);
        // #Cythisiax Fixed - built in robot radio never got the channels of its keys (issue 142)
        SubscribeLocalEvent<SiliconInternalRadioComponent, EncryptionChannelsChangedEvent>(OnChannelsChanged);
        SubscribeLocalEvent<HeadsetComponent, RadioReceiveAttemptEvent>(OnWornHeadsetReceiveAttempt);
    }

    // #Cythisiax Added - hand the channels of the robot's keys to its transmitter and receiver (issue 142)
    private void OnChannelsChanged(EntityUid uid, SiliconInternalRadioComponent component, EncryptionChannelsChangedEvent args)
    {
        if (TryComp<IntrinsicRadioTransmitterComponent>(uid, out var transmitter))
            transmitter.Channels = new(args.Component.Channels);

        if (TryComp<ActiveRadioComponent>(uid, out var receiver))
            receiver.Channels = new(args.Component.Channels);
    }

    // #Cythisiax Added - a robot wearing a headset would get every shared channel twice, so the headset stays quiet
    // for channels the built in radio already hears. Channels only the headset has still come through it (issue 142)
    private void OnWornHeadsetReceiveAttempt(EntityUid uid, HeadsetComponent component, ref RadioReceiveAttemptEvent args)
    {
        if (!component.IsEquipped)
            return;

        var wearer = Transform(uid).ParentUid;
        if (HasComp<SiliconInternalRadioComponent>(wearer)
            && HasComp<IntrinsicRadioReceiverComponent>(wearer)
            && TryComp<ActiveRadioComponent>(wearer, out var radio)
            && radio.Channels.Contains(args.Channel.ID)
            && CanUseRadio(wearer))
        {
            args.Cancelled = true;
        }
    }

    private void OnRadioSendAttempt(EntityUid uid, SiliconInternalRadioComponent component, ref RadioSendAttemptEvent args)
    {
        if (!CanUseRadio(uid))
            args.Cancelled = true;
    }

    private void OnRadioReceiveAttempt(EntityUid uid, SiliconInternalRadioComponent component, ref RadioReceiveAttemptEvent args)
    {
        if (!CanUseRadio(uid))
            args.Cancelled = true;
    }

    private void OnGetDefaultRadioChannel(EntityUid uid, SiliconInternalRadioComponent component, GetDefaultRadioChannelEvent args)
    {
        if (TryComp<EncryptionKeyHolderComponent>(uid, out var keyHolder))
            args.Channel ??= keyHolder.DefaultChannel;
    }

    private bool CanUseRadio(EntityUid uid)
    {
        return !TryComp<MobStateComponent>(uid, out var state) || state.CurrentState == MobState.Alive;
    }
}
