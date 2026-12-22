// #Misfits Add - Restricts marked storage to opening only from hand or ground.

using Content.Shared._ft14.Storage.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Storage;
using Robust.Shared.Containers;

namespace Content.Shared._ft14.Storage;

public sealed partial class HandOrGroundStorageSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<HandOrGroundStorageComponent, StorageInteractAttemptEvent>(OnStorageInteractAttempt);
    }

    /// <summary>
    /// Wizden's storage interaction attempt does not carry the opener, so this allows the open when the
    /// storage lies on the ground or is held in someone's hand, and cancels it while it sits in any other container.
    /// </summary>
    private void OnStorageInteractAttempt(Entity<HandOrGroundStorageComponent> ent, ref StorageInteractAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!_container.TryGetContainingContainer((ent.Owner, null, null), out var container))
            return;

        if (_hands.IsHolding(container.Owner, ent.Owner, out _))
            return;

        args.Cancelled = true;
    }
}
