// #Cythisiax Added - ported from fork Content.Server/_Misfits/Factory/StartableMachineSystem.cs
// SPDX-License-Identifier: AGPL-3.0-or-later
// Adapted from Goob Station / Trauma Station

using Content.Shared._ft14.Factory;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.DeviceLinking.Payloads;
using Content.Shared.DeviceLinking.Systems; // #Cythisiax Edited - Wizden DeviceLinkSystem is shared
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Factory;

public sealed partial class StartableMachineSystem : EntitySystem
{
    [Dependency] private DeviceLinkSystem _device = default!; // #Cythisiax Edited - Wizden DeviceLinkSystem replaces SharedDeviceLinkSystem
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private EntityQuery<StartableMachineComponent> _query = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StartableMachineComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<StartableMachineComponent, SignalReceivedEvent>(OnSignalReceived);
        SubscribeLocalEvent<StartableMachineComponent, SignalReceivedEvent<LogicStatePayload>>(OnLogicSignalReceived); // #Cythisiax Edited - Wizden signal state is a typed payload
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<StartableMachineComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.AutoStartQueued)
                continue;

            comp.AutoStartQueued = false;
            TryAutoStart((uid, comp));
        }
    }

    private void OnInit(Entity<StartableMachineComponent> ent, ref ComponentInit args)
    {
        _device.EnsureSinkPorts(ent, ent.Comp.StartPort, ent.Comp.AutoStartPort);
        _device.EnsureSourcePorts(ent, ent.Comp.StartedPort, ent.Comp.CompletedPort, ent.Comp.FailedPort);
    }

    private void OnSignalReceived(Entity<StartableMachineComponent> ent, ref SignalReceivedEvent args)
    {
        // plain signals without a payload are treated as a pulse
        HandleSignal(ent, args.Port, SignalState.Momentary);
    }

    private void OnLogicSignalReceived(Entity<StartableMachineComponent> ent, ref SignalReceivedEvent<LogicStatePayload> args)
    {
        HandleSignal(ent, args.Port, args.Data.State);
    }

    private void HandleSignal(Entity<StartableMachineComponent> ent, ProtoId<SinkPortPrototype> port, SignalState state)
    {
        if (port == ent.Comp.StartPort)
        {
            if (state != SignalState.Low)
                TryStart((ent, ent.Comp));
        }
        else if (port == ent.Comp.AutoStartPort)
        {
            ent.Comp.AutoStart = state switch
            {
                SignalState.Momentary => !ent.Comp.AutoStart,
                SignalState.High => true,
                _ => false
            };
        }
    }

    #region Public API

    /// <summary>
    /// Starts the machine if powered.
    /// </summary>
    public bool TryStart(Entity<StartableMachineComponent?> ent)
    {
        if (!_query.Resolve(ent, ref ent.Comp)
            || !_power.IsPowered(ent.Owner))
            return false;

        var ev = new MachineStartedEvent();
        RaiseLocalEvent(ent, ref ev);
        return true;
    }

    /// <summary>
    /// Starts the machine if powered and autostart is enabled.
    /// </summary>
    public bool TryAutoStart(Entity<StartableMachineComponent?> ent)
    {
        if (!_query.Resolve(ent, ref ent.Comp)
            || !ent.Comp.AutoStart)
            return false;

        return TryStart(ent);
    }

    /// <summary>
    /// Invokes a port if the machine is powered.
    /// </summary>
    public void InvokeIfPowered(EntityUid uid, [ForbidLiteral] string port)
    {
        if (_power.IsPowered(uid))
            _device.InvokePort(uid, port);
    }

    /// <summary>
    /// Invoke the start port if powered.
    /// </summary>
    public void Started(Entity<StartableMachineComponent?> ent)
    {
        if (!_query.Resolve(ent, ref ent.Comp))
            return;

        InvokeIfPowered(ent, ent.Comp.StartedPort);
    }

    /// <summary>
    /// Invoke the completed port if powered.
    /// Also queues an autostart if <c>autoStart</c> is true
    /// </summary>
    public void Completed(Entity<StartableMachineComponent?> ent, bool autoStart = true)
    {
        if (!_query.Resolve(ent, ref ent.Comp))
            return;

        InvokeIfPowered(ent, ent.Comp.CompletedPort);

        if (autoStart)
            ent.Comp.AutoStartQueued = true;
    }

    /// <summary>
    /// Invoke the failed port if powered.
    /// </summary>
    public void Failed(Entity<StartableMachineComponent?> ent, bool autoStart = true)
    {
        if (!_query.Resolve(ent, ref ent.Comp))
            return;

        InvokeIfPowered(ent, ent.Comp.FailedPort);

        if (autoStart)
            ent.Comp.AutoStartQueued = true;
    }

    #endregion
}
