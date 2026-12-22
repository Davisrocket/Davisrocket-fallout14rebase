// #Misfits Add - Server system for Vault-Tec Retractable Blades augment.
// Handles blade toggle action: spawns/despawns a melee weapon in the user's hand.

using Content.Shared._ft14.Augments;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;

namespace Content.Server._ft14.Augments;

/// <summary>
/// Manages retractable blade deployment/retraction via toggle action.
/// Spawns a blade weapon entity in the performer's hand on deploy,
/// deletes it on retract or when the implant is removed.
/// </summary>
public sealed partial class AugmentRetractableBladesSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Toggle event fires on the implant entity (action container)
        SubscribeLocalEvent<AugmentRetractableBladesComponent, ToggleRetractableBladesEvent>(OnToggle);
        // Clean up spawned blade if the implant is destroyed or removed
        SubscribeLocalEvent<AugmentRetractableBladesComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnToggle(Entity<AugmentRetractableBladesComponent> ent, ref ToggleRetractableBladesEvent args)
    {
        if (args.Handled)
            return;

        var performer = args.Performer;

        if (ent.Comp.Deployed)
            Retract(ent, performer);
        else
            Deploy(ent, performer);

        args.Handled = true;
    }

    /// <summary>Extend the blades — spawn a weapon entity in the performer's hand.</summary>
    private void Deploy(Entity<AugmentRetractableBladesComponent> ent, EntityUid performer)
    {
        var blade = Spawn(ent.Comp.BladePrototype, Transform(performer).Coordinates);

        if (_hands.TryPickupAnyHand(performer, blade))
        {
            ent.Comp.BladeEntity = blade;
            ent.Comp.Deployed = true;
            _audio.PlayPvs(ent.Comp.DeploySound, performer);
            _popup.PopupEntity(Loc.GetString("augment-retractable-blades-deploy"), performer, performer);
        }
        else
        {
            // No free hand available — can't deploy
            QueueDel(blade);
            _popup.PopupEntity(Loc.GetString("augment-retractable-blades-no-hand"), performer, performer);
        }
    }

    /// <summary>Retract the blades — delete the spawned weapon entity.</summary>
    private void Retract(Entity<AugmentRetractableBladesComponent> ent, EntityUid performer)
    {
        if (ent.Comp.BladeEntity is { } blade && !Deleted(blade))
            QueueDel(blade);

        ent.Comp.BladeEntity = null;
        ent.Comp.Deployed = false;
        _audio.PlayPvs(ent.Comp.RetractSound, performer);
        _popup.PopupEntity(Loc.GetString("augment-retractable-blades-retract"), performer, performer);
    }

    private void OnShutdown(Entity<AugmentRetractableBladesComponent> ent, ref ComponentShutdown args)
    {
        // If removed while deployed, clean up the blade entity
        if (ent.Comp.BladeEntity is { } blade && !Deleted(blade))
            QueueDel(blade);
    }
}
