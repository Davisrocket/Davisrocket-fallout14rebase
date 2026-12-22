// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ft14.Genetics.Mutations;
using Robust.Shared.Network;
using Robust.Shared.Prototypes; // #Cythisiax Added

namespace Content.Shared._ft14.Genetics.Abilities;

/// <summary>
/// Force-adds the listed markings to the mob when this mutation is added.
/// Used by Felinized so the ears and tail actually show up on the mutated body.
/// Removal is handled by the polymorph reverting to the original body.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AddMarkingsMutationComponent : Component
{
    /// <summary>
    /// Marking prototype ids to force onto the mob.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<Content.Shared.Humanoid.Markings.MarkingPrototype>> Markings = new(); // #Cythisiax Edited - typed ids for Wizden markings
}

public sealed partial class AddMarkingsMutationSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private GeneticsAppearanceSystem _appearance = default!; // #Cythisiax Edited - Wizden visual body

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AddMarkingsMutationComponent, MutationAddedEvent>(OnAdded);
    }

    private void OnAdded(Entity<AddMarkingsMutationComponent> ent, ref MutationAddedEvent args)
    {
        // server-authoritative, marking changes are networked through humanoid appearance.
        // this also runs when mutations transfer to a polymorphed body, so the felinid
        // body gets its ears and tail after the transformation.
        if (_net.IsClient)
            return;

        // #Cythisiax Edited - Wizden keeps markings on visual organs; GeneticsAppearanceSystem skips ones already present
        var target = args.Target.Owner;
        foreach (var marking in ent.Comp.Markings)
            _appearance.TryAddMarking(target, marking);
    }
}
