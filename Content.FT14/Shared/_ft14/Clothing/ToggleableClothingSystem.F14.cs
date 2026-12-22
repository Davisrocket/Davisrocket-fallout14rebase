// #Cythisiax Added - multi-piece suits, moved out of Wizden's ToggleableClothingSystem.cs unchanged
using System.Linq;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory.Events;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Clothing.EntitySystems;

public sealed partial class ToggleableClothingSystem
{
    // #Cythisiax Added - fallback action for suits that attach several pieces and do not name an action
    private static readonly EntProtoId DefaultMultiPieceAction = "ActionToggleSuitPiece";

    /// <summary>
    ///     #Cythisiax Added - stops the suit from being unequipped while any attached piece is still deployed
    ///     (<see cref="ToggleableClothingComponent.BlockUnequipWhenAttached"/>).
    /// </summary>
    private void OnToggleableUnequipAttempt(EntityUid uid, ToggleableClothingComponent component, BeingUnequippedAttemptEvent args)
    {
        if (!component.BlockUnequipWhenAttached)
            return;

        if (GetAttachedToggleStatus(uid, component) == ToggleableClothingAttachedStatus.NoneToggled)
            return;

        _popupSystem.PopupEntity(Loc.GetString("toggleable-clothing-remove-all-attached-first"), args.User, args.User);
        args.Cancel();
    }

    /// <summary>
    ///     #Cythisiax Added - a single piece was picked in the piece-toggle UI.
    /// </summary>
    private void OnToggleClothingMessage(EntityUid uid, ToggleableClothingComponent component, ToggleableClothingUiMessage args)
    {
        var piece = GetEntity(args.AttachedClothingUid);

        if (!component.ClothingUids.ContainsKey(piece))
            return;

        ToggleSinglePiece(args.Actor, uid, piece, component);
    }

    /// <summary>
    ///     Toggles all attached pieces together: deploys every piece if none is out, otherwise retracts the ones that are out.
    /// </summary>
    private void ToggleClothing(EntityUid user, EntityUid target, ToggleableClothingComponent component)
    {
        if (component.Container == null || component.ClothingUids.Count == 0)
            return;

        // #Cythisiax Edited - the multi-piece path. Single-piece suits take the same route with one entry.
        var previousStatus = GetAttachedToggleStatus(target, component);

        if (previousStatus == ToggleableClothingAttachedStatus.NoneToggled)
        {
            foreach (var (piece, slot) in component.ClothingUids.ToList())
            {
                EquipPiece(user, target, piece, slot, component);
            }
        }
        else
        {
            foreach (var (piece, slot) in component.ClothingUids.ToList())
            {
                if (!component.Container.Contains(piece))
                    RetractPiece(user, target, piece, slot);
            }
        }

        RaiseToggledEvent(user, target, previousStatus, component);
    }

    /// <summary>
    ///     #Cythisiax Added - toggles one piece of a multi-piece suit.
    /// </summary>
    private void ToggleSinglePiece(EntityUid user, EntityUid target, EntityUid piece, ToggleableClothingComponent component)
    {
        if (component.Container == null || !component.ClothingUids.TryGetValue(piece, out var slot))
            return;

        var previousStatus = GetAttachedToggleStatus(target, component);

        if (component.Container.Contains(piece))
            EquipPiece(user, target, piece, slot, component);
        else
            RetractPiece(user, target, piece, slot);

        RaiseToggledEvent(user, target, previousStatus, component);
    }

    /// <summary>
    ///     #Cythisiax Added - moves a piece from the suit's container onto the wearer. When the slot is already occupied
    ///     the piece is skipped, unless <see cref="ToggleableClothingComponent.ReplaceCurrentClothing"/> is set.
    /// </summary>
    private void EquipPiece(EntityUid user, EntityUid target, EntityUid piece, string slot, ToggleableClothingComponent component)
    {
        var parent = Transform(target).ParentUid;

        if (_inventorySystem.TryGetSlotEntity(parent, slot, out var current))
        {
            if (!component.ReplaceCurrentClothing || !TryComp<AttachedClothingComponent>(piece, out var attached))
            {
                _popupSystem.PopupEntity(Loc.GetString("toggleable-clothing-remove-first", ("entity", current)), user, user);
                return;
            }

            attached.ClothingContainer ??= _containerSystem.EnsureContainer<ContainerSlot>(piece, attached.ClothingContainerId);

            // The replacement slot on the piece is already holding something, so the swap cannot happen.
            if (attached.ClothingContainer.ContainedEntity != null)
                return;

            if (!_inventorySystem.TryUnequip(user, parent, slot))
                return;

            _containerSystem.Insert(current.Value, attached.ClothingContainer);
        }

        _inventorySystem.TryEquip(user, parent, piece, slot, triggerHandContact: true);
    }

    /// <summary>
    ///     #Cythisiax Added - takes a deployed piece off the wearer and puts it back into the suit's container, and
    ///     returns anything it had replaced.
    /// </summary>
    private void RetractPiece(EntityUid user, EntityUid target, EntityUid piece, string slot)
    {
        var parent = Transform(target).ParentUid;

        if (!_inventorySystem.TryUnequip(user, parent, slot, force: true))
            return;

        if (!TryComp<AttachedClothingComponent>(piece, out var attached) || attached.ClothingContainer == null)
            return;

        if (attached.ClothingContainer.ContainedEntity is { } stored)
            _inventorySystem.TryEquip(parent, stored, slot, force: true);
    }

    /// <summary>
    ///     #Cythisiax Added - raises <see cref="ToggleableClothingToggledEvent"/> only when the suit as a whole goes
    ///     from fully retracted to fully deployed or the reverse.
    /// </summary>
    private void RaiseToggledEvent(
        EntityUid user,
        EntityUid target,
        ToggleableClothingAttachedStatus previousStatus,
        ToggleableClothingComponent component)
    {
        var currentStatus = GetAttachedToggleStatus(target, component);

        if (previousStatus == currentStatus)
            return;

        if (previousStatus == ToggleableClothingAttachedStatus.NoneToggled
            && currentStatus == ToggleableClothingAttachedStatus.AllToggled)
        {
            RaiseLocalEvent(target, new ToggleableClothingToggledEvent(user, true));
            return;
        }

        if (previousStatus == ToggleableClothingAttachedStatus.AllToggled
            && currentStatus == ToggleableClothingAttachedStatus.NoneToggled)
        {
            RaiseLocalEvent(target, new ToggleableClothingToggledEvent(user, false));
        }
    }

    // #Cythisiax Added - taken out of OnInit
    private void UseListContainerForMultiPiece(EntityUid uid, ToggleableClothingComponent component)
    {
        // #Cythisiax Fixed - power armor inherits ClothingOuterHardsuitBase's one-item ContainerSlot. Only the first
        // piece fit, so the gauntlets, boots and power systems were left on the floor when the suit spawned.
        // A suit with several pieces gets a generic container instead, while it is still empty.
        var pieces = component.ClothingPrototypes.Count;
        if (component.ClothingPrototype != null && !component.ClothingPrototypes.ContainsKey(component.Slot))
            pieces++;

        if (pieces > 1 && component.Container is ContainerSlot slot && slot.ContainedEntity == null)
        {
            _containerSystem.ShutdownContainer(slot);
            component.Container = _containerSystem.EnsureContainer<Container>(uid, component.ContainerId);
        }
    }

    // #Cythisiax Added - taken out of OnMapInit
    private void SpawnPieces(EntityUid uid, ToggleableClothingComponent component)
    {
        // #Cythisiax Edited - spawn every piece (clothingPrototype is merged in as one more piece) once, on first init.
        // A reloaded suit already has its ClothingUids, so only the action is (re)ensured below.
        if (component.ClothingUids.Count == 0)
        {
            if (component.ClothingPrototype is { } single && !component.ClothingPrototypes.ContainsKey(component.Slot))
                component.ClothingPrototypes.Add(component.Slot, single);

            var xform = Transform(uid);

            foreach (var (slot, prototype) in component.ClothingPrototypes)
            {
                var spawned = Spawn(prototype, xform.Coordinates);
                var attachedClothing = EnsureComp<AttachedClothingComponent>(spawned);
                attachedClothing.AttachedUid = uid;
                Dirty(spawned, attachedClothing);

                component.ClothingUids.Add(spawned, slot);
                _containerSystem.Insert(spawned, component.Container!, containerXform: xform);
            }

            Dirty(uid, component);
        }
    }

    /// <summary>
    ///     #Cythisiax Added - whether a given attached piece is currently out on the wearer. Used by the piece-toggle UI.
    /// </summary>
    public bool IsPieceDeployed(EntityUid toggleable, EntityUid piece, ToggleableClothingComponent? component = null)
    {
        if (!Resolve(toggleable, ref component) || component.Container == null)
            return false;

        return !component.Container.Contains(piece);
    }

    /// <summary>
    ///     #Cythisiax Added - status of the attached pieces: none deployed, some deployed, or all deployed.
    /// </summary>
    public ToggleableClothingAttachedStatus GetAttachedToggleStatus(EntityUid toggleable, ToggleableClothingComponent? component = null)
    {
        if (!Resolve(toggleable, ref component))
            return ToggleableClothingAttachedStatus.NoneToggled;

        var container = component.Container;
        var attachedClothings = component.ClothingUids;

        // If entity don't have any attached clothings it means none toggled
        if (container == null || attachedClothings.Count == 0)
            return ToggleableClothingAttachedStatus.NoneToggled;

        var toggledCount = attachedClothings.Keys.Count(piece => !container.Contains(piece));

        if (toggledCount == 0)
            return ToggleableClothingAttachedStatus.NoneToggled;

        if (toggledCount < attachedClothings.Count)
            return ToggleableClothingAttachedStatus.PartlyToggled;

        return ToggleableClothingAttachedStatus.AllToggled;
    }
}

/// <summary>
///     #Cythisiax Added - raised on a toggleable clothing item after its attached clothing is deployed
///     (<see cref="Activated"/> true) or retracted. From the Fallout14 fork.
/// </summary>
public readonly record struct ToggleableClothingToggledEvent(EntityUid User, bool Activated);

/// <summary>
///     #Cythisiax Added - status of the attached pieces of a toggleable clothing item.
/// </summary>
[Serializable, NetSerializable]
public enum ToggleableClothingAttachedStatus : byte
{
    NoneToggled,
    PartlyToggled,
    AllToggled
}
