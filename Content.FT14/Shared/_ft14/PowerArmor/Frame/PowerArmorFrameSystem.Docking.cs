// #Cythisiax Added - Power armour frame docking at the station.
using System.Numerics;
using Content.Shared.DoAfter;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Map;
using Robust.Shared.Physics;

namespace Content.Shared._ft14.PowerArmor.Frame;

public sealed partial class PowerArmorFrameSystem
{
    [Dependency] private PullingSystem _pulling = default!;

    private void InitializeDocking()
    {
        SubscribeLocalEvent<PowerArmorFrameComponent, GetVerbsEvent<AlternativeVerb>>(OnFrameAltVerbs);
        SubscribeLocalEvent<PowerArmorFrameComponent, PowerArmorDockDoAfterEvent>(OnDockDoAfter);
        SubscribeLocalEvent<PowerArmorFrameComponent, ComponentShutdown>(OnFrameShutdown);
        SubscribeLocalEvent<PowerArmorFrameComponent, AnchorStateChangedEvent>(OnFrameAnchorChanged);

        SubscribeLocalEvent<PowerArmorStationComponent, GetVerbsEvent<AlternativeVerb>>(OnStationAltVerbs);
        SubscribeLocalEvent<PowerArmorStationComponent, GetVerbsEvent<Verb>>(OnStationVerbs);
        SubscribeLocalEvent<PowerArmorStationComponent, AnchorStateChangedEvent>(OnStationAnchorChanged);
        SubscribeLocalEvent<PowerArmorStationComponent, ComponentShutdown>(OnStationShutdown);
    }

    private void OnFrameAltVerbs(Entity<PowerArmorFrameComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || _vehicle.HasOperator(ent.Owner))
            return;

        var user = args.User;
        var frame = ent;

        if (ent.Comp.DockedStation is { } docked)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("pa-frame-verb-undock"),
                Priority = 2,
                Act = () => StartDock(user, frame, docked, true),
            });
        }
        else if (FindStation(ent) is { } station)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("pa-frame-verb-dock-at-station"),
                Priority = 2,
                Act = () => StartDock(user, frame, station, false),
            });
        }

        // Tell the player why the normal enter verb is missing.
        if (!HasComp<PowerArmorProficiencyComponent>(user) && NeedsTraining(ent))
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("pa-frame-verb-need-training"),
                Disabled = true,
                Message = Loc.GetString("pa-frame-verb-need-training-message"),
                Priority = 1,
            });
        }
    }

    private void OnStationVerbs(Entity<PowerArmorStationComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (args.CanAccess && args.CanInteract && ent.Comp.DockedFrame is { } frame)
            args.Verbs.Add(PartsWindowVerb(frame, args.User));
    }

    private void OnStationAltVerbs(Entity<PowerArmorStationComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        var station = ent.Owner;

        if (ent.Comp.DockedFrame is { } dockedFrame && TryComp<PowerArmorFrameComponent>(dockedFrame, out var dockedComp))
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("pa-frame-verb-undock-frame"),
                Priority = 2,
                Act = () => StartDock(user, (dockedFrame, dockedComp), station, true),
            });
        }
        else if (FindFrame(ent) is { } frame)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("pa-frame-verb-dock-frame"),
                Priority = 2,
                Act = () => StartDock(user, frame, station, false),
            });
        }
    }

    /// <summary>Nearest free station within its own dock range of the frame. Maps place cranes unanchored too, so those count.</summary>
    private EntityUid? FindStation(Entity<PowerArmorFrameComponent> frame)
    {
        var coords = Transform(frame.Owner).Coordinates;
        EntityUid? best = null;
        var bestDist = float.MaxValue;

        foreach (var station in _lookup.GetEntitiesInRange<PowerArmorStationComponent>(coords, 6f))
        {
            if (station.Comp.DockedFrame != null)
                continue;

            if (!_transform.InRange(coords, Transform(station.Owner).Coordinates, station.Comp.DockRange))
                continue;

            var dist = Distance(frame.Owner, station.Owner);
            if (dist >= bestDist)
                continue;

            best = station.Owner;
            bestDist = dist;
        }

        return best;
    }

    /// <summary>Nearest undocked, empty frame within the station's dock range.</summary>
    private Entity<PowerArmorFrameComponent>? FindFrame(Entity<PowerArmorStationComponent> station)
    {
        var coords = Transform(station.Owner).Coordinates;
        Entity<PowerArmorFrameComponent>? best = null;
        var bestDist = float.MaxValue;

        foreach (var frame in _lookup.GetEntitiesInRange<PowerArmorFrameComponent>(coords, station.Comp.DockRange))
        {
            if (frame.Comp.DockedStation != null || _vehicle.HasOperator(frame.Owner))
                continue;

            var dist = Distance(frame.Owner, station.Owner);
            if (dist >= bestDist)
                continue;

            best = frame;
            bestDist = dist;
        }

        return best;
    }

    private float Distance(EntityUid a, EntityUid b)
    {
        return Vector2.Distance(_transform.GetWorldPosition(a), _transform.GetWorldPosition(b));
    }

    private void StartDock(EntityUid user, Entity<PowerArmorFrameComponent> frame, EntityUid station, bool undock)
    {
        var args = new DoAfterArgs(EntityManager, user, frame.Comp.DockDelay,
            new PowerArmorDockDoAfterEvent(GetNetEntity(station), undock), frame.Owner, target: frame.Owner, used: station)
        {
            BreakOnMove = true,
            NeedHand = false,
        };

        _doAfter.TryStartDoAfter(args);
    }

    private void OnDockDoAfter(Entity<PowerArmorFrameComponent> ent, ref PowerArmorDockDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (args.Undock)
        {
            Undock(ent);
            return;
        }

        var station = GetEntity(args.Station);
        if (!TryComp<PowerArmorStationComponent>(station, out var stationComp) || !CanDock(ent, (station, stationComp)))
        {
            _popup.PopupClient(Loc.GetString("pa-frame-popup-dock-failed"), ent.Owner, args.User);
            return;
        }

        Dock(ent, (station, stationComp));
    }

    private bool CanDock(Entity<PowerArmorFrameComponent> frame, Entity<PowerArmorStationComponent> station)
    {
        if (frame.Comp.DockedStation != null || station.Comp.DockedFrame != null)
            return false;

        if (_vehicle.HasOperator(frame.Owner) || _container.IsEntityInContainer(frame.Owner))
            return false;

        return _transform.InRange(Transform(frame.Owner).Coordinates, Transform(station.Owner).Coordinates, station.Comp.DockRange);
    }

    private void Dock(Entity<PowerArmorFrameComponent> frame, Entity<PowerArmorStationComponent> station)
    {
        // Players drag frames, and loose cranes, into place.
        StopPull(frame.Owner);
        StopPull(station.Owner);

        _transform.SetCoordinates(frame.Owner, Transform(station.Owner).Coordinates);
        _transform.SetLocalRotation(frame.Owner, Angle.Zero);

        if (Transform(station.Owner).Anchored)
        {
            if (!_transform.AnchorEntity(frame.Owner))
                return;
        }
        else
        {
            // Anchoring would snap the frame to the tile centre, away from a crane that stands off the grid. Hold both
            // still instead: a static body cannot be pushed or pulled.
            _physics.TrySetBodyType(frame.Owner, BodyType.Static);
            _physics.TrySetBodyType(station.Owner, BodyType.Static);
        }

        frame.Comp.DockedStation = station.Owner;
        station.Comp.DockedFrame = frame.Owner;
        Dirty(frame);
        Dirty(station);
    }

    private void StopPull(EntityUid uid)
    {
        if (TryComp<PullableComponent>(uid, out var pullable) && _pulling.IsPulled(uid, pullable))
            _pulling.TryStopPull(uid, pullable);
    }

    /// <summary>Releases the frame from its station and unanchors it. Safe to call when not docked.</summary>
    private void Undock(Entity<PowerArmorFrameComponent> frame)
    {
        var stationUid = frame.Comp.DockedStation;
        if (stationUid == null)
            return;

        // Clear the links first so the anchor change handlers see a frame that is no longer docked.
        frame.Comp.DockedStation = null;
        Dirty(frame);

        if (TryComp<PowerArmorStationComponent>(stationUid, out var station) && station.DockedFrame == frame.Owner)
        {
            station.DockedFrame = null;
            Dirty(stationUid.Value, station);
            ReleaseStation(stationUid.Value);
        }

        if (!TerminatingOrDeleted(frame.Owner))
        {
            if (Transform(frame.Owner).Anchored)
                _transform.Unanchor(frame.Owner);

            // Unanchoring makes the body Dynamic; a frame walks as a KinematicController like any mob mover.
            _physics.TrySetBodyType(frame.Owner, BodyType.KinematicController);
        }
    }

    private void OnFrameShutdown(Entity<PowerArmorFrameComponent> ent, ref ComponentShutdown args)
    {
        if (_timing.ApplyingState || ent.Comp.DockedStation is not { } stationUid)
            return;

        if (TryComp<PowerArmorStationComponent>(stationUid, out var station) && station.DockedFrame == ent.Owner)
        {
            station.DockedFrame = null;
            Dirty(stationUid, station);
            ReleaseStation(stationUid);
        }
    }

    /// <summary>Lets an unanchored station move again after <see cref="Dock"/> held it still.</summary>
    private void ReleaseStation(EntityUid station)
    {
        if (!TerminatingOrDeleted(station) && !Transform(station).Anchored)
            _physics.TrySetBodyType(station, BodyType.Dynamic);
    }

    private void OnFrameAnchorChanged(Entity<PowerArmorFrameComponent> ent, ref AnchorStateChangedEvent args)
    {
        // Someone unanchored the frame by other means: forget the dock.
        if (_timing.ApplyingState || args.Anchored || args.Detaching || ent.Comp.DockedStation == null)
            return;

        Undock(ent);
    }

    private void OnStationAnchorChanged(Entity<PowerArmorStationComponent> ent, ref AnchorStateChangedEvent args)
    {
        // Anchoring a crane snaps it to the grid, away from the frame, so either change ends the dock.
        if (_timing.ApplyingState || ent.Comp.DockedFrame is not { } frame)
            return;

        if (TryComp<PowerArmorFrameComponent>(frame, out var comp))
            Undock((frame, comp));
    }

    private void OnStationShutdown(Entity<PowerArmorStationComponent> ent, ref ComponentShutdown args)
    {
        if (_timing.ApplyingState || ent.Comp.DockedFrame is not { } frame)
            return;

        if (TryComp<PowerArmorFrameComponent>(frame, out var comp))
            Undock((frame, comp));
    }
}
