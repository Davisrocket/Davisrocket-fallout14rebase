// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Medical.Surgery;

// Organ surgery. Cavity and brain actions are passed on to their own parts of this class.
public sealed partial class F14SurgerySystem
{
    [Dependency] private SharedRottingSystem _organRot = default!;

    // As live: far more than any body has rotted, so a fresh heart also holds off rot from then on.
    private static readonly TimeSpan FreshOrganRotReduction = TimeSpan.FromSeconds(2147483648);

    private bool OrganConditionMet(EntityUid body, EntityUid part, F14SurgeryPrototype surgery)
    {
        if (surgery.Organ is not { } category)
            return true;

        var organ = FindInternalOrgan(body, category);
        if (!surgery.OrganMissing)
            return organ != null;

        // Still on offer until the new organ is sealed in.
        if (organ is { } present)
            return (GetMarks(present) & F14SurgeryMarks.OrganReattached) != 0;

        return HasRoomForOrgan(body, category);
    }

    private bool TryFindHeldPart(EntityUid user, F14SurgeryPrototype surgery, F14SurgeryToolKind kind, out EntityUid item)
    {
        if (kind == F14SurgeryToolKind.Limb)
            return TryFindHeldLimb(user, surgery, out item);

        item = default;
        return surgery.Organ is { } category && TryFindHeldOrgan(user, category, out item);
    }

    private void DoOrganAction(
        EntityUid user,
        EntityUid body,
        EntityUid part,
        F14SurgeryPrototype surgery,
        F14SurgeryStepPrototype step)
    {
        switch (step.Action)
        {
            case F14SurgeryAction.Lobotomize:
                Lobotomize(body);
                return;
            case F14SurgeryAction.MendBrain:
                MendBrain(body);
                return;
            case F14SurgeryAction.InsertCavityItem:
                InsertCavityItem(user, part);
                return;
            case F14SurgeryAction.RemoveCavityItem:
                RemoveCavityItem(user, body, part);
                return;
            case F14SurgeryAction.RemoveEnclaveCharge:
                RemoveEnclaveCharge(user, body);
                return;
        }

        if (surgery.Organ is not { } category)
            return;

        switch (step.Action)
        {
            case F14SurgeryAction.RemoveOrgan:
                RemoveSurgeryOrgan(user, body, category);
                break;
            case F14SurgeryAction.InsertOrgan:
                InsertSurgeryOrgan(user, body, part, category, step);
                break;
            case F14SurgeryAction.SealOrgan:
                if (FindInternalOrgan(body, category) is { } organ
                    && TryComp<F14SurgeryPartComponent>(organ, out var state))
                    state.Marks &= ~F14SurgeryMarks.OrganReattached;
                break;
        }
    }

    private bool IsOrganActionDone(EntityUid body, EntityUid part, F14SurgeryPrototype surgery, F14SurgeryStepPrototype step)
    {
        switch (step.Action)
        {
            case F14SurgeryAction.Lobotomize:
                return IsLobotomized(body);
            case F14SurgeryAction.MendBrain:
                return !IsLobotomized(body);
            case F14SurgeryAction.InsertCavityItem:
                return HasCavityItem(part);
            case F14SurgeryAction.RemoveCavityItem:
                return !HasCavityItem(part);
            case F14SurgeryAction.RemoveEnclaveCharge:
                return !_microBomb.HasCharge(body);
        }

        if (surgery.Organ is not { } category)
            return false;

        var organ = FindInternalOrgan(body, category);
        return step.Action switch
        {
            F14SurgeryAction.RemoveOrgan => organ == null,
            F14SurgeryAction.InsertOrgan => organ != null,
            F14SurgeryAction.SealOrgan => organ is not { } present
                                          || (GetMarks(present) & F14SurgeryMarks.OrganReattached) == 0,
            _ => false,
        };
    }

    private EntityUid? FindInternalOrgan(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        foreach (var organ in _body.EnumerateOrgans<OrganComponent>((body, null)))
        {
            if (organ.Comp1.Category == category)
                return organ.Owner;
        }

        return null;
    }

    /// <summary>Whether this kind of body is born with such an organ. Others have nowhere to put one.</summary>
    private bool HasRoomForOrgan(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        if (!TryComp<InitialBodyComponent>(body, out var initial))
            return true;

        // Read through a local: the access analyzer only allows reads of InitialBodyComponent.
        var organs = initial.Organs;
        return organs.ContainsKey(category);
    }

    private bool TryFindHeldOrgan(EntityUid user, ProtoId<OrganCategoryPrototype> category, out EntityUid item)
    {
        foreach (var held in _hands.EnumerateHeld((user, null)))
        {
            if (!TryComp<OrganComponent>(held, out var organ) || organ.Category != category)
                continue;

            item = held;
            return true;
        }

        item = default;
        return false;
    }

    /// <summary>Cuts the organ out into the surgeon's hand, or leaves it on the floor if their hands are full.</summary>
    private void RemoveSurgeryOrgan(EntityUid user, EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        if (FindInternalOrgan(body, category) is not { } organ
            || !_containers.TryGetContainer(body, BodyComponent.ContainerID, out var container))
            return;

        EntityUid? parent = null;
        if (TryComp<ChildOrganComponent>(organ, out var child))
        {
            var oldParent = child.Parent;
            parent = oldParent;
            _organTree.Orphan((organ, child));
        }

        if (!_containers.Remove(organ, container, force: true))
        {
            if (parent is { } kept)
                _organTree.Relate((kept, null), (organ, null));
            return;
        }

        EnsureComp<F14SurgeryOrganHistoryComponent>(organ).OriginalBody = body;

        if (TryComp<F14SurgeryPartComponent>(organ, out var state))
            state.Marks &= ~F14SurgeryMarks.OrganReattached;

        _hands.TryPickupAnyHand(user, organ);
    }

    /// <summary>Moves the held organ into the body, under the part being operated on, not yet sealed.</summary>
    private void InsertSurgeryOrgan(
        EntityUid user,
        EntityUid body,
        EntityUid part,
        ProtoId<OrganCategoryPrototype> category,
        F14SurgeryStepPrototype step)
    {
        if (FindInternalOrgan(body, category) != null
            || !TryFindHeldOrgan(user, category, out var organ)
            || !_containers.TryGetContainer(body, BodyComponent.ContainerID, out var container)
            || !_hands.TryDrop((user, null), organ, doDropInteraction: false))
            return;

        // An organ torn out some other way can still think it hangs off its old owner.
        if (TryComp<ChildOrganComponent>(organ, out var child))
            _organTree.Orphan((organ, child));

        if (!_containers.Insert(organ, container, force: true))
        {
            _hands.PickupOrDrop(user, organ);
            return;
        }

        if (child != null && TryComp<ParentOrganComponent>(part, out var parent))
            _organTree.Relate((part, parent), (organ, child));

        EnsureComp<F14SurgeryPartComponent>(organ).Marks |= F14SurgeryMarks.OrganReattached;
        ApplyFreshOrgan(user, body, organ, step);
    }

    /// <summary>The one-off good a transplanted organ does: only its first time in, and not back into its old body.</summary>
    private void ApplyFreshOrgan(EntityUid user, EntityUid body, EntityUid organ, F14SurgeryStepPrototype step)
    {
        var history = EnsureComp<F14SurgeryOrganHistoryComponent>(organ);
        if (history.Used)
            return;

        // Used up even when it goes back where it came from, as live.
        history.Used = true;
        if (history.OriginalBody == body)
            return;

        if (step.FreshOrganHeals.Count > 0 && TryComp<DamageableComponent>(body, out var damageable))
        {
            var damage = _damageable.GetPositiveDamage((body, damageable));
            var healing = new DamageSpecifier();
            foreach (var type in step.FreshOrganHeals)
            {
                if (damage.DamageDict.TryGetValue(type, out var amount))
                    healing.DamageDict[type] = -amount;
            }

            _damageable.TryChangeDamage(body,
                healing,
                ignoreResistances: true,
                interruptsDoAfters: false,
                origin: user,
                ignoreGlobalModifiers: true);
        }

        if (step.FreshOrganResetsRot)
            _organRot.ReduceAccumulator(body, FreshOrganRotReduction);
    }
}
