// #Cythisiax Added - ported from fork Content.Server/Nyanotrasen/Laundry/LaundrySystem.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ft14.Laundry;
using Content.Shared.Destructible;
using Content.Shared.Storage;
using Robust.Shared.Containers;

namespace Content.Server._ft14.Laundry;

// I just wanted the sprite to change states when it broke.

public sealed partial class LaundrySystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearanceSystem = default!;
    [Dependency] private SharedContainerSystem _containerSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WashingMachineComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<WashingMachineComponent, BreakageEventArgs>(OnBreak);
        SubscribeLocalEvent<WashingMachineComponent, EntInsertedIntoContainerMessage>(OnContainerModified);
        SubscribeLocalEvent<WashingMachineComponent, EntRemovedFromContainerMessage>(OnContainerModified);
    }

    private void OnMapInit(EntityUid uid, WashingMachineComponent component, MapInitEvent args)
    {
        if (!_containerSystem.TryGetContainer(uid, "storagebase", out var container))
            return;

        _appearanceSystem.SetData(uid, StorageVisuals.HasContents, container.ContainedEntities.Count > 0);
    }

    private void OnBreak(EntityUid uid, WashingMachineComponent component, BreakageEventArgs args)
    {
        _appearanceSystem.SetData(uid, WashingMachineVisualState.Broken, true);
    }

    private void OnContainerModified(EntityUid uid, WashingMachineComponent component, ContainerModifiedMessage args)
    {
        if (args.Container.ID == "storagebase")
            _appearanceSystem.SetData(uid, StorageVisuals.HasContents, args.Container.ContainedEntities.Count > 0);
    }
}
