// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Gibbing;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Medical.Surgery;

// Hiding a small item in the chest. It sits in a container of ours on the torso organ, which nothing else opens.
public sealed partial class F14SurgerySystem
{
    private const string CavityContainer = "f14_surgery_cavity";

    private static readonly ProtoId<ItemSizePrototype> TinyItem = "Tiny";
    private static readonly ProtoId<ItemSizePrototype> SmallItem = "Small";

    private bool HasCavityItem(EntityUid part)
    {
        return TryGetCavityItem(part, out _, out _);
    }

    private bool TryGetCavityItem(EntityUid part, out EntityUid item, out BaseContainer container)
    {
        item = default;
        container = default!;

        if (!_containers.TryGetContainer(part, CavityContainer, out var found)
            || found.ContainedEntities.Count == 0)
            return false;

        item = found.ContainedEntities[0];
        container = found;
        return true;
    }

    /// <summary>Puts the item in the surgeon's active hand, or else the one in the other, into the chest.</summary>
    private void InsertCavityItem(EntityUid user, EntityUid part)
    {
        if (HasCavityItem(part))
            return;

        var held = _hands.GetActiveItem((user, null));
        if (held == null)
        {
            foreach (var other in _hands.EnumerateHeld((user, null)))
            {
                held = other;
                break;
            }
        }

        if (held is not { } item
            || HasComp<VirtualItemComponent>(item)
            || !TryComp<ItemComponent>(item, out var itemComp)
            || itemComp.Size != TinyItem && itemComp.Size != SmallItem)
        {
            _popup.PopupEntity(Loc.GetString("f14-surgery-popup-cavity-item"), user, user);
            return;
        }

        if (!_hands.TryDrop((user, null), item, doDropInteraction: false))
            return;

        var container = _containers.EnsureContainer<ContainerSlot>(part, CavityContainer);
        EnsureComp<F14SurgeryCavityComponent>(part);

        if (!_containers.Insert(item, container))
            _hands.PickupOrDrop(user, item);
    }

    private void RemoveCavityItem(EntityUid user, EntityUid body, EntityUid part)
    {
        if (!TryGetCavityItem(part, out var item, out var container))
            return;

        // Given a place to go, or it would be put back among the body's organs.
        if (_containers.Remove(item, container, force: true, destination: _transform.GetMoverCoordinates(body)))
            _hands.TryPickupAnyHand(user, item);
    }

    [SubscribeLocalEvent]
    private void OnCavityBodyGibbed(
        Entity<F14SurgeryCavityComponent> part,
        ref BodyRelayedEvent<BeingGibbedEvent> args)
    {
        DropCavityItem(part);
    }

    [SubscribeLocalEvent]
    private void OnCavityPartGibbed(Entity<F14SurgeryCavityComponent> part, ref BeingGibbedEvent args)
    {
        DropCavityItem(part);
    }

    // Also covers the whole body being deleted: this is raised before the item is flagged along with it.
    [SubscribeLocalEvent]
    private void OnCavityTerminating(Entity<F14SurgeryCavityComponent> part, ref EntityTerminatingEvent args)
    {
        DropCavityItem(part);
    }

    private void DropCavityItem(EntityUid part)
    {
        if (!TryGetCavityItem(part, out var item, out var container) || TerminatingOrDeleted(item))
            return;

        // Nowhere to drop it when the whole map is going away.
        var coords = _transform.GetMoverCoordinates(part);
        if (!coords.EntityId.IsValid()
            || TerminatingOrDeleted(coords.EntityId)
            || Transform(part).MapUid is not { } map
            || TerminatingOrDeleted(map))
            return;

        _containers.Remove(item, container, force: true, destination: coords);
    }
}
