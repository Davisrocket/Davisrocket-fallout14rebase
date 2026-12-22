// #Cythisiax Added - the parts of the frame's vertibird seat that both sides have to agree on
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;

namespace Content.Shared._ft14.Vertibird;

public sealed partial class SharedVertibirdSystem
{
    [Dependency] private SharedBuckleSystem _buckle = default!;

    private void InitializePowerArmor()
    {
        SubscribeLocalEvent<PowerArmorFrameComponent, BuckleAttemptEvent>(OnFrameBuckleAttempt);
        SubscribeLocalEvent<PowerArmorPilotComponent, UnbuckleAlertEvent>(OnPilotUnbuckleAlert);
    }

    /// <summary>Vertibird seats are the only thing a frame can be strapped to.</summary>
    private void OnFrameBuckleAttempt(Entity<PowerArmorFrameComponent> ent, ref BuckleAttemptEvent args)
    {
        if (!HasComp<VertibirdComponent>(args.Strap.Owner))
            args.Cancelled = true;
    }

    private void OnPilotUnbuckleAlert(Entity<PowerArmorPilotComponent> ent, ref UnbuckleAlertEvent args)
    {
        if (args.Handled || !TryGetSeatedFrame(ent.Owner, out var frame, out _))
            return;

        args.Handled = _buckle.TryUnbuckle(frame, ent.Owner, popup: true);
    }

    /// <summary>
    /// The same rule as for anyone strapped in: clicking your own craft gets you up on the ground and opens the
    /// panel in the air.
    /// </summary>
    private bool TryFramePilotClick(Entity<VertibirdComponent> ent, EntityUid user)
    {
        if (!TryGetSeatedFrame(user, out var frame, out var craft) || craft != ent.Owner)
            return false;

        if (ent.Comp.State is VertibirdFlightState.Grounded or VertibirdFlightState.Starting)
            _buckle.TryUnbuckle(frame, user, popup: true);
        else
            _interaction.InteractionActivate(user, ent.Owner);

        return true;
    }

    /// <summary>The frame this pilot is inside, if it is strapped into a vertibird.</summary>
    private bool TryGetSeatedFrame(EntityUid pilot, out EntityUid frame, out EntityUid craft)
    {
        frame = default;
        craft = default;

        if (!TryComp<PowerArmorPilotComponent>(pilot, out var comp) ||
            comp.Frame is not { } inside ||
            !TryComp<BuckleComponent>(inside, out var buckle) ||
            buckle.BuckledTo is not { } strap ||
            !HasComp<VertibirdComponent>(strap))
        {
            return false;
        }

        frame = inside;
        craft = strap;
        return true;
    }
}
