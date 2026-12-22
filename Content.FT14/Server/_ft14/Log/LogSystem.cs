// #Cythisiax Added - ported from fork Content.Server/Botany/Systems/LogSystem.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Random;
using Content.Shared.Tools.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;

namespace Content.Server._ft14.Log;

public sealed partial class LogSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _handsSystem = default!;
    [Dependency] private SharedContainerSystem _containerSystem = default!;
    [Dependency] private RandomHelperSystem _randomHelper = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    /// <summary>
    ///     Tool quality a held item needs to split a log. Wizden's equivalent of the fork's SharpComponent.
    /// </summary>
    public static readonly string SharpQuality = "Slicing";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LogComponent, InteractUsingEvent>(OnInteractUsing);
    }

    private void OnInteractUsing(EntityUid uid, LogComponent component, InteractUsingEvent args)
    {
        if (!_tool.HasQuality(args.Used, SharpQuality))
            return;

        // if in some container, try pick up, else just drop to world
        var inContainer = _containerSystem.IsEntityInContainer(uid);
        var pos = Transform(uid).Coordinates;

        for (var i = 0; i < component.SpawnCount; i++)
        {
            var plank = Spawn(component.SpawnedPrototype, pos);

            if (inContainer)
                _handsSystem.PickupOrDrop(args.User, plank);
            else
            {
                var xform = Transform(plank);
                _containerSystem.AttachParentToContainerOrGrid((plank, xform));
                xform.LocalRotation = 0;
                _randomHelper.RandomOffset(plank, 0.25f);
            }
        }

        QueueDel(uid);
    }

    /// Misfits
    public bool IsGrinderChoppable(EntityUid uid)
    {
        return TryComp<LogComponent>(uid, out var log) && log.GrinderChoppable;
    }

    /// Misfits
    public List<EntityUid> ChopAt(EntityUid uid, EntityCoordinates coordinates, LogComponent? component = null)
    {
        var spawned = new List<EntityUid>();

        if (!Resolve(uid, ref component))
            return spawned;

        for (var i = 0; i < component.SpawnCount; i++)
        {
            var plank = Spawn(component.SpawnedPrototype, coordinates);
            _randomHelper.RandomOffset(plank, 0.25f);
            spawned.Add(plank);
        }

        QueueDel(uid);
        return spawned;
    }
}
