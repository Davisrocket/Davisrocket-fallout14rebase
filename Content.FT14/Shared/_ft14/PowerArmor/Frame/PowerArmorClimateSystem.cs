// #Cythisiax Added - Power armour frame: climate control toggle for the pilot.
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Popups;
using Content.Shared.Toggleable;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Network;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Gives the pilot a climate control toggle while a working torso with <see cref="PowerArmorClimateControlComponent"/>
/// is fitted. Switching it raises <see cref="PowerArmorClimateChangedEvent"/> on the frame; a server system seals the air.
/// It does not subscribe to the frame events itself, <see cref="PowerArmorEnergySystem"/> calls into it.
/// </summary>
public sealed partial class PowerArmorClimateSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private VehicleSystem _vehicle = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private PowerArmorEnergySystem _energy = default!;

    public override void Initialize()
    {
        base.Initialize();

        // The action lives in the torso's action container, so the event is raised on the torso part.
        SubscribeLocalEvent<PowerArmorClimateControlComponent, ToggleActionEvent>(OnToggle);
    }

    /// <summary>
    /// Makes the pilot's climate action match the fitted, intact torso. Server only.
    /// </summary>
    public void Refresh(Entity<PowerArmorFrameComponent> frame, EntityUid? pilot)
    {
        if (_net.IsClient)
            return;

        if (pilot is not { } user)
        {
            SetClimate(frame, false);
            return;
        }

        var marker = EnsureComp<PowerArmorPilotActionsComponent>(user);
        marker.Frame = frame.Owner;

        EntityUid? wanted = null;
        if (_energy.TryGetIntactPart(frame.Owner, PowerArmorPartSlot.Torso, out var torso)
            && HasComp<PowerArmorClimateControlComponent>(torso))
        {
            wanted = torso.Owner;
        }

        if (marker.Torso == wanted)
            return;

        RevokeTorso(frame, user, marker);

        if (wanted is { } fitted && TryComp<PowerArmorClimateControlComponent>(fitted, out var climate))
        {
            marker.Torso = fitted;
            if (_actions.AddAction(user, ref climate.ActionEntity, climate.Action, fitted))
            {
                marker.ClimateAction = climate.ActionEntity;
                _actions.SetToggled(climate.ActionEntity, false);
            }
        }
    }

    /// <summary>
    /// Takes the climate action back from a pilot who left. Server only.
    /// </summary>
    public void Revoke(Entity<PowerArmorFrameComponent> frame, EntityUid pilot)
    {
        if (_net.IsClient || TerminatingOrDeleted(pilot))
            return;

        if (TryComp<PowerArmorPilotActionsComponent>(pilot, out var marker))
            RevokeTorso(frame, pilot, marker);
    }

    /// <summary>
    /// Switches climate control on or off and tells the server to seal or unseal the air. Server only.
    /// </summary>
    public void SetClimate(Entity<PowerArmorFrameComponent> frame, bool on)
    {
        if (_net.IsClient || frame.Comp.ClimateOn == on)
            return;

        frame.Comp.ClimateOn = on;
        Dirty(frame.Owner, frame.Comp);

        var pilot = _vehicle.GetOperatorOrNull(frame.Owner);
        if (pilot != null
            && TryComp<PowerArmorPilotActionsComponent>(pilot, out var marker)
            && marker.ClimateAction is { } action
            && Exists(action))
        {
            _actions.SetToggled(action, on);
        }

        var ev = new PowerArmorClimateChangedEvent(frame.Owner, on);
        RaiseLocalEvent(frame.Owner, ref ev);

        if (pilot != null)
            _popup.PopupEntity(Loc.GetString(on ? "pa-climate-on" : "pa-climate-off"), frame.Owner, pilot.Value);
    }

    private void RevokeTorso(Entity<PowerArmorFrameComponent> frame, EntityUid pilot, PowerArmorPilotActionsComponent marker)
    {
        if (marker.Torso != null)
            SetClimate(frame, false);

        if (marker.ClimateAction is { } action
            && Exists(action)
            && TryComp<ActionComponent>(action, out var comp)
            && comp.AttachedEntity == pilot)
        {
            _actions.RemoveAction(pilot, action);
        }

        marker.Torso = null;
        marker.ClimateAction = null;
    }

    private void OnToggle(EntityUid uid, PowerArmorClimateControlComponent comp, ToggleActionEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        if (!TryComp<PowerArmorPartComponent>(uid, out var part)
            || part.Broken
            || part.Frame is not { } frameUid
            || !TryComp<PowerArmorFrameComponent>(frameUid, out var frame))
            return;

        var on = !frame.ClimateOn;
        if (on && !frame.Powered)
        {
            _popup.PopupEntity(Loc.GetString("pa-climate-no-power"), frameUid, args.Performer);
            return;
        }

        SetClimate(new Entity<PowerArmorFrameComponent>(frameUid, frame), on);
        args.Handled = true;
    }
}
