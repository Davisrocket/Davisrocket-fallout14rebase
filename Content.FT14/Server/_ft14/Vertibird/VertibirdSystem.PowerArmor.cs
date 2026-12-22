// #Cythisiax Added - power armour frames in vertibird seats. The frame is strapped in with its pilot still inside:
// the frame is the seat occupant, the pilot holds the seat's role (flying, actions, camera, the drop).
using System.Linq;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared._ft14.Vertibird;
using Content.Shared.Alert;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Vehicle.Systems;

namespace Content.Server._ft14.Vertibird;

public sealed partial class VertibirdSystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private VehicleSystem _vehicle = default!;

    /// <summary>
    /// What takes the seat for this person: the frame they are inside, otherwise themselves.
    /// </summary>
    private EntityUid Seated(EntityUid person)
    {
        return TryComp<PowerArmorPilotComponent>(person, out var pilot) &&
               pilot.Frame is { } frame &&
               Transform(person).ParentUid == frame
            ? frame
            : person;
    }

    /// <summary>
    /// Who a seat occupant stands for: the pilot of a frame, otherwise the occupant itself.
    /// </summary>
    private EntityUid Person(VertibirdComponent vertibird, EntityUid seated)
    {
        if (vertibird.FrameRiders.TryGetValue(seated, out var rider))
            return rider;

        // the pilot lookup is only valid on a vehicle
        if (HasComp<PowerArmorFrameComponent>(seated) && _vehicle.GetOperatorOrNull(seated) is { } pilot)
            return pilot;

        return seated;
    }

    private void SeatFramePilot(Entity<VertibirdComponent> ent, EntityUid frame, EntityUid pilot, Entity<StrapComponent> strap)
    {
        ent.Comp.FrameRiders[frame] = pilot;

        // hidden too, so nothing of theirs is drawn over the craft
        HideOccupant(pilot);

        // the frame has no HUD, so the pilot gets the unstrap alert
        _alerts.ShowAlert(pilot, strap.Comp.BuckledAlertType);
    }

    private void UnseatFramePilot(Entity<VertibirdComponent> ent, EntityUid frame, EntityUid pilot)
    {
        ent.Comp.FrameRiders.Remove(frame);

        if (TerminatingOrDeleted(pilot))
            return;

        UnhideOccupant(pilot);
        _alerts.ClearAlertCategory(pilot, SharedBuckleSystem.BuckledAlertCategory);

        // Pulled out of the frame by force: they are left inside the craft, so put them back in the world
        // and let them fall like anyone else who is no longer strapped in.
        if (Transform(pilot).ParentUid != ent.Owner)
            return;

        _transform.SetMapCoordinates(pilot, _transform.GetMapCoordinates(pilot));
        DropUnbuckledOccupant(ent, pilot, pilot);
    }

    /// <summary>
    /// Climbing out is refused while strapped in, but an admin or the like can still take the pilot out.
    /// The empty frame then leaves its seat.
    /// </summary>
    private void ReleaseAbandonedFrames(Entity<VertibirdComponent> ent)
    {
        if (ent.Comp.FrameRiders.Count == 0)
            return;

        foreach (var (frame, pilot) in ent.Comp.FrameRiders.ToArray())
        {
            if (TerminatingOrDeleted(frame))
                ent.Comp.FrameRiders.Remove(frame);
            else if (_vehicle.GetOperatorOrNull(frame) != pilot)
                _buckle.Unbuckle(frame, null);
        }
    }
}
