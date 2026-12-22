// #Misfits Add - Server system for Vault-Tec Targeting HUD augment.
// Manages the passive targeting HUD lifecycle and gun spread reduction.

using Content.Shared._ft14.Augments;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Implants;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Server._ft14.Augments;

/// <summary>
/// Manages the targeting HUD implant lifecycle:
/// adds/removes the active marker on the body when the implant is inserted/removed,
/// and applies gun spread reduction via the GunRefreshModifiers event.
/// </summary>
public sealed partial class AugmentTargetingHudSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedGunSystem _gun = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Implant lifecycle
        SubscribeLocalEvent<AugmentTargetingHudComponent, ImplantImplantedEvent>(OnImplanted);
        // #Cythisiax Edited - ImplantRemovedEvent replaces the old ComponentShutdown lookup of SubdermalImplantComponent.ImplantedEntity
        SubscribeLocalEvent<AugmentTargetingHudComponent, ImplantRemovedEvent>(OnRemoved);

        // #Cythisiax Edited - Wizden's GunRefreshModifiersEvent is raised on the gun and (via the port's SharedGunSystem
        // edit) on the entity holding it, so handle it on the marker the holder carries
        SubscribeLocalEvent<AugmentTargetingHudActiveComponent, GunRefreshModifiersEvent>(OnGunRefreshModifiers);
    }

    private void OnImplanted(Entity<AugmentTargetingHudComponent> ent, ref ImplantImplantedEvent args)
    {
        var body = args.Implanted;

        // Place passive marker on the body
        var active = EnsureComp<AugmentTargetingHudActiveComponent>(body);
        active.SpreadReduction = ent.Comp.SpreadReduction;
        Dirty(body, active);

        RefreshHeldGuns(body);

        _popup.PopupEntity(Loc.GetString("augment-targeting-hud-online"), body, body);
    }

    private void OnRemoved(Entity<AugmentTargetingHudComponent> ent, ref ImplantRemovedEvent args)
    {
        var body = args.Implanted;

        if (TerminatingOrDeleted(body))
            return;

        RemComp<AugmentTargetingHudActiveComponent>(body);
        RefreshHeldGuns(body);
    }

    private void OnGunRefreshModifiers(Entity<AugmentTargetingHudActiveComponent> ent, ref GunRefreshModifiersEvent args)
    {
        // Reduce spread — lower angles = tighter grouping
        var keepFraction = 1.0 - ent.Comp.SpreadReduction;
        args.MinAngle = new Angle((double) args.MinAngle * keepFraction);
        args.MaxAngle = new Angle((double) args.MaxAngle * keepFraction);
        args.AngleIncrease = new Angle((double) args.AngleIncrease * keepFraction);
    }

    /// <summary>
    /// Wizden caches gun modifiers, so tell the guns in the holder's hands to recompute them when the marker changes.
    /// </summary>
    private void RefreshHeldGuns(EntityUid body)
    {
        foreach (var held in _hands.EnumerateHeld(body))
        {
            if (HasComp<GunComponent>(held))
                _gun.RefreshModifiers(held);
        }
    }
}
