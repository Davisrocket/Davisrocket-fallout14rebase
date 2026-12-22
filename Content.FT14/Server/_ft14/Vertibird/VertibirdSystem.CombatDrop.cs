// #Cythisiax Added - ported from fork Vertibird/Aircraft (Misfits) onto Wizden + CMU z-levels; see Content.FT14/Resources/Locale and F14Pending notes.
// #Misfits Add - Power armour combat drop out of a cruising vertibird.
using System.Numerics;
using Content.Server.Camera;
using Content.Shared._ft14.PowerArmor;
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared._ft14.Vertibird;
using Content.Shared._ft14.ZLevels.Core.Components;
using Content.Shared.Camera;

namespace Content.Server._ft14.Vertibird;

public sealed partial class VertibirdSystem
{
    [Dependency] private CameraRecoilSystem _recoil = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;

    /// <summary>
    /// The occupant currently being unbuckled by a combat drop. OnUnstrapAttempt blocks
    /// every airborne unbuckle, which is what keeps unarmoured passengers inside; this is
    /// the one sanctioned exemption, scoped to the single TryUnbuckle call that sets it.
    /// </summary>
    private EntityUid? _combatDropUnbuckling;

    private void InitializeCombatDrop()
    {
        SubscribeLocalEvent<VertibirdCombatDropComponent, VertibirdCombatDropActionEvent>(OnCombatDrop);
        SubscribeLocalEvent<VertibirdCombatDropComponent, ComponentShutdown>(OnCombatDropShutdown);
    }

    /// <summary>
    /// Grants or revokes the drop action as a seat changes hands. Only power armour
    /// occupants get it; anyone else would be jumping to their death.
    /// </summary>
    private void RefreshCombatDropSeat(Entity<VertibirdComponent> ent, EntityUid? occupant, bool boarding)
    {
        if (occupant is not { } rider || !TryComp<VertibirdCombatDropComponent>(ent, out var drop))
            return;

        if (!boarding)
        {
            if (drop.DropActions.Remove(rider, out var existing))
                _actions.RemoveAction(rider, existing);

            return;
        }

        if (!CanCombatDrop(rider) || drop.DropActions.ContainsKey(rider))
            return;

        EntityUid? action = null;
        _actions.AddAction(rider, ref action, drop.DropAction, ent.Owner);

        if (action != null)
            drop.DropActions[rider] = action.Value;
    }

    private void OnCombatDrop(Entity<VertibirdCombatDropComponent> ent, ref VertibirdCombatDropActionEvent args)
    {
        if (args.Handled)
            return;

        var rider = args.Performer;

        if (!TryComp<VertibirdComponent>(ent, out var vertibird) ||
            vertibird.State != VertibirdFlightState.Cruising)
        {
            _popup.PopupEntity(Loc.GetString("vertibird-drop-not-cruising"), ent, rider);
            return;
        }

        // The suit is what makes this survivable. Losing it mid-flight revokes the option.
        if (!CanCombatDrop(rider))
        {
            _popup.PopupEntity(Loc.GetString("vertibird-drop-needs-power-armor"), ent, rider);
            return;
        }

        // Refuses at ground level: the map below depth 0 is the underground, and
        // dropping onto it would put the rider beneath the world.
        if (!TryGetLevelBelow(ent.Owner, out var belowMap, out var landingPosition))
        {
            _popup.PopupEntity(Loc.GetString("vertibird-drop-no-ground"), ent, rider);
            return;
        }

        args.Handled = true;

        // The airborne unbuckle block exists to stop unarmoured passengers stepping out.
        // The suit is the exemption, so flag this one unbuckle as sanctioned.
        // In a power armour frame it is the frame that sits in the seat and takes the drop, pilot inside
        var seated = Seated(rider);
        _combatDropUnbuckling = seated;
        var unbuckled = _buckle.TryUnbuckle(seated, user: null, popup: false);
        _combatDropUnbuckling = null;

        // Still strapped in means something else refused the unbuckle; dropping a
        // buckled occupant through the floor would leave the seat state inconsistent.
        if (!unbuckled)
            return;

        // TryMove teleports between levels rather than routing through MZ falling,
        // so no impact damage is applied. That is the point: they land unscathed.
        // #Cythisiax Fixed - was always one level down, which can be a building's upper floor with no ground, so riders ended up in space (issue 218)
        var dropOffset = -1;
        if (TryComp<CMUZLevelMapComponent>(Transform(ent).MapUid, out var currentLevel))
            dropOffset = belowMap.Comp.Depth - currentLevel.Depth;

        if (!_zLevels.TryMove(seated, dropOffset, worldPosition: landingPosition))
            return;

        SendVertibirdEmote(ent.Owner, "vertibird-rp-combat-drop");
        DoImpact(ent, rider);
    }

    /// <summary>
    /// Worn power armour or a power armour frame makes the drop survivable.
    /// </summary>
    private bool CanCombatDrop(EntityUid rider)
    {
        return HasComp<PowerArmorWornComponent>(rider) || HasComp<PowerArmorPilotComponent>(rider);
    }

    /// <summary>
    /// Cracks the ground and rattles the screens of everyone close enough to see it.
    /// </summary>
    private void DoImpact(Entity<VertibirdCombatDropComponent> ent, EntityUid rider)
    {
        var landing = _transform.GetMapCoordinates(rider);

        Spawn(ent.Comp.ImpactEffect, landing);
        _audio.PlayPvs(ent.Comp.ImpactSound, rider);

        var range = ent.Comp.ShakeRange;
        foreach (var nearby in _lookup.GetEntitiesInRange(landing, range))
        {
            if (nearby == rider || !HasComp<CameraRecoilComponent>(nearby))
                continue;

            var delta = _transform.GetMapCoordinates(nearby).Position - landing.Position;
            var distance = delta.Length();

            // Straight linear falloff; anyone at the edge of the radius feels nothing.
            var strength = ent.Comp.ShakeStrength * (1f - distance / range);
            if (strength <= 0f)
                continue;

            // Kick away from the impact. Directly on top of it, pick an arbitrary axis.
            var direction = distance > 0.01f ? delta / distance : new Vector2(0f, 1f);
            _recoil.KickCamera(nearby, direction * strength);
        }
    }

    private void OnCombatDropShutdown(Entity<VertibirdCombatDropComponent> ent, ref ComponentShutdown args)
    {
        foreach (var (rider, action) in ent.Comp.DropActions)
        {
            _actions.RemoveAction(rider, action);
        }

        ent.Comp.DropActions.Clear();
    }
}
