// #Cythisiax Added - ported from fork Content.Server/_Goobstation/DeviceNetwork/DeviceCustomFrequencySystem.cs
using Content.Shared._ft14.DeviceNetwork;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Systems;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;

namespace Content.Server._ft14.DeviceNetwork;

public sealed partial class DeviceCustomFrequencySystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _userInterface = default!;
    [Dependency] private DeviceNetworkSystem _deviceNetwork = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<DeviceCustomFrequencyComponent, BeforeActivatableUIOpenEvent>(OnBeforeActivatableUIOpen);
        SubscribeLocalEvent<DeviceCustomFrequencyComponent, GetVerbsEvent<AlternativeVerb>>(AddUiVerb);

        Subs.BuiEvents<DeviceCustomFrequencyComponent>(DeviceCustomFrequencyUiKey.Key,
            subs =>
        {
            subs.Event<DeviceCustomFrequencyChangeMessage>(OnFrequencyChange);
        });
    }

    private static uint? GetReceiveFrequency(DeviceNetworkComponent device)
    {
        return device.ReceiveFrequency?.FrequencyId;
    }

    private void OnBeforeActivatableUIOpen(Entity<DeviceCustomFrequencyComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        if (!TryComp<DeviceNetworkComponent>(ent.Owner, out var device))
            return;

        var newState = new DeviceCustomFrequencyUserInterfaceState(GetReceiveFrequency(device));
        _userInterface.SetUiState(ent.Owner, DeviceCustomFrequencyUiKey.Key, newState);
    }

    private void AddUiVerb(Entity<DeviceCustomFrequencyComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!TryComp<DeviceNetworkComponent>(ent.Owner, out var device))
            return;

        var uiOpen = _userInterface.IsUiOpen(ent.Owner, DeviceCustomFrequencyUiKey.Key, args.User);
        var user = args.User;
        if (!uiOpen)
        {
            AlternativeVerb verb = new()
            {
                Act = () =>
                {
                    var newState = new DeviceCustomFrequencyUserInterfaceState(GetReceiveFrequency(device));
                    _userInterface.SetUiState(ent.Owner, DeviceCustomFrequencyUiKey.Key, newState);
                    _userInterface.OpenUi(ent.Owner, DeviceCustomFrequencyUiKey.Key, user);
                },
                Text = "Change Frequency"
            };
            args.Verbs.Add(verb);
        }
    }

    private void OnFrequencyChange(Entity<DeviceCustomFrequencyComponent> ent, ref DeviceCustomFrequencyChangeMessage args)
    {
        if (!ent.Comp.FrequencyChange
            || !TryComp<DeviceNetworkComponent>(ent.Owner, out var device)
            || args.Frequency > ent.Comp.MaxFrequency
            || args.Frequency < ent.Comp.MinFrequency)
            return;

        var oldFrequency = GetReceiveFrequency(device);

        var ev = new DeviceNetworkFrequencyChangedEvent(oldFrequency, args.Frequency);
        RaiseLocalEvent(ent.Owner, ref ev);
        if (ev.Cancelled)
        {
            _popup.PopupEntity("Unable to set frequency. Try another frequency.", ent.Owner, PopupType.Medium);
            return;
        }

        // Wizden's DeviceFrequency wraps a ushort; custom frequencies are bounded to 1000-9999 by the checks above.
        var frequency = new DeviceFrequency((ushort) args.Frequency);
        _deviceNetwork.SetReceiveFrequency(ent.Owner, frequency);
        _deviceNetwork.SetTransmitFrequency(ent.Owner, frequency);

        var newState = new DeviceCustomFrequencyUserInterfaceState(GetReceiveFrequency(device));
        _userInterface.SetUiState(ent.Owner, DeviceCustomFrequencyUiKey.Key, newState);
    }
}
