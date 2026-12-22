// #Cythisiax Added - ported from fork Content.Server/_Misfits/Factory/SignalPowerSwitchSystem.cs
// SPDX-License-Identifier: AGPL-3.0-or-later
// Adapted from Goob Station / Trauma Station

using Content.Shared._ft14.Factory;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.DeviceLinking.Systems; // #Cythisiax Edited - Wizden DeviceLinkSystem is shared
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems; // #Cythisiax Edited - PowerReceiverSystem is shared in Wizden

namespace Content.Server._ft14.Factory;

public sealed partial class SignalPowerSwitchSystem : EntitySystem
{
    [Dependency] private DeviceLinkSystem _device = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!; // #Cythisiax Edited - Wizden power receiver API

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SignalPowerSwitchComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SignalPowerSwitchComponent, SignalReceivedEvent>(OnSignalReceived);
        SubscribeLocalEvent<SignalPowerSwitchComponent, PowerChangedEvent>(OnPowerChanged);
    }

    private void OnMapInit(Entity<SignalPowerSwitchComponent> ent, ref MapInitEvent args)
    {
        var (uid, comp) = ent;
        _device.EnsureSinkPorts(uid, comp.TogglePort, comp.OnPort, comp.OffPort);
        _device.EnsureSourcePorts(uid, comp.PoweredPort);
    }

    private void OnSignalReceived(Entity<SignalPowerSwitchComponent> ent, ref SignalReceivedEvent args)
    {
        var (uid, comp) = ent;
        var toggle = true;
        if (args.Port == comp.OnPort)
            toggle = !_power.IsPowered(uid);
        else if (args.Port == comp.OffPort)
            toggle = _power.IsPowered(uid);
        else if (args.Port != comp.TogglePort)
            return;

        if (toggle)
            _power.TogglePower(uid);
    }

    private void OnPowerChanged(Entity<SignalPowerSwitchComponent> ent, ref PowerChangedEvent args)
    {
        var (uid, comp) = ent;
        _device.SendSignal(uid, comp.PoweredPort, args.Powered);
    }
}
