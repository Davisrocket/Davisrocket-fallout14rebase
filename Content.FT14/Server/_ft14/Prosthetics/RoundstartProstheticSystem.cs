// #Cythisiax Edited - nubody port of the fork's RoundstartProstheticSystem. The fork read the prosthetic choices out of the
// character profile's custom base layers and swapped Shitmed body parts. Wizden has no such profile field, so the choice
// is a trait (Traits/prosthetics.yml) whose special, ReplaceOrganSpecial, calls this system when the character spawns.
using Content.Shared._ft14.EntityEffects;
using Content.Shared.Body;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Prosthetics;

/// <summary>
/// Swaps a whole body organ (a hand or foot) for another organ prototype, keeping its place in the body's organ tree.
/// </summary>
public sealed partial class RoundstartProstheticSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private OrganRelationSystem _relation = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    /// <summary>
    /// Replaces the organ of the given category with a fresh <paramref name="replacementProto"/>.
    /// </summary>
    /// <returns>True when the organ was swapped.</returns>
    public bool ReplaceOrgan(EntityUid bodyUid, ProtoId<OrganCategoryPrototype> category, EntProtoId<OrganComponent> replacementProto)
    {
        if (!TryComp<BodyComponent>(bodyUid, out var body)
            || !_container.TryGetContainer(bodyUid, BodyComponent.ContainerID, out var container))
        {
            Log.Warning($"Cannot place roundstart prosthetic {replacementProto} on {ToPrettyString(bodyUid)}: it has no body.");
            return false;
        }

        if (GeneticsOrganHelpers.FindOrgan(_body, (bodyUid, body), category) is not { } existing)
        {
            Log.Warning($"Cannot place roundstart prosthetic {replacementProto} on {ToPrettyString(bodyUid)}: it has no {category} organ.");
            return false;
        }

        // The old organ's place in the tree (a hand hangs off an arm). Hands and feet have no children of their own.
        EntityUid? parent = null;
        if (TryComp<ChildOrganComponent>(existing, out var child))
        {
            var oldParent = child.Parent;
            parent = oldParent;
        }

        _relation.Orphan(existing);
        if (!_container.Remove(existing, container, reparent: false, force: true))
        {
            Log.Warning($"Could not take the {category} organ out of {ToPrettyString(bodyUid)} for a roundstart prosthetic.");
            return false;
        }

        var replacement = Spawn(replacementProto.Id, Transform(bodyUid).Coordinates);
        if (_container.Insert(replacement, container, force: true))
        {
            if (parent is { } parentUid && HasComp<ChildOrganComponent>(replacement) && HasComp<ParentOrganComponent>(parentUid))
                _relation.Relate(parentUid, replacement);

            QueueDel(existing);
            return true;
        }

        // Put the natural organ back rather than leave the character limbless.
        Del(replacement);
        if (_container.Insert(existing, container, force: true) && parent is { } oldParentUid
            && HasComp<ChildOrganComponent>(existing) && HasComp<ParentOrganComponent>(oldParentUid))
            _relation.Relate(oldParentUid, existing);

        Log.Warning($"Could not attach roundstart prosthetic {replacementProto} to {ToPrettyString(bodyUid)} ({category}).");
        return false;
    }
}
