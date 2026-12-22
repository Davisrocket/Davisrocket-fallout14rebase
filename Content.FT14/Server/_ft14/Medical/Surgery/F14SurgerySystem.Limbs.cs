// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using System.Linq;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Medical.Surgery;

// Amputation and reattachment. A limb is an organ plus its child organs (an arm and its hand).
public sealed partial class F14SurgerySystem
{
    [Dependency] private DetachableOrganSystem _limbDetach = default!;
    [Dependency] private MetaDataSystem _limbMeta = default!;

    private static readonly ProtoId<OrganCategoryPrototype> LimbHeadCategory = "Head";
    private static readonly ProtoId<DamageTypePrototype> LimbBloodloss = "Bloodloss";

    /// <summary>Bloodloss for losing the head, the fork's vital part damage.</summary>
    private const int HeadLossDamage = 100;

    // What the fork healed for sealing a reattached part: twice the part's self healing, a tenth of that for caustic.
    private static readonly (ProtoId<DamageTypePrototype> Type, int Amount)[] ReattachHealing =
    {
        ("Blunt", -10),
        ("Slash", -10),
        ("Piercing", -10),
        ("Heat", -10),
        ("Cold", -10),
        ("Shock", -10),
        ("Caustic", -1),
    };

    /// <summary>A limb can only be put on while it is missing, or until it has been sealed.</summary>
    private bool LimbConditionMet(EntityUid body, EntityUid part, F14SurgeryPrototype surgery)
    {
        if (surgery.MissingLimb is not { } missing)
            return true;

        var present = false;
        foreach (var limb in FindLimbs(body, missing))
        {
            if ((GetMarks(limb) & F14SurgeryMarks.PartReattached) != 0)
                return true;

            present = true;
        }

        return !present && HasRoomForOrgan(body, missing);
    }

    /// <summary>A severed or prosthetic limb of the kind the surgery puts back, in one of the surgeon's hands.</summary>
    private bool TryFindHeldLimb(EntityUid user, F14SurgeryPrototype surgery, out EntityUid item)
    {
        item = default;
        if (surgery.MissingLimb is not { } missing)
            return false;

        foreach (var held in _hands.EnumerateHeld((user, null)))
        {
            if (!TryGetLimbRoot(held, missing, out _))
                continue;

            item = held;
            return true;
        }

        return false;
    }

    /// <summary>
    /// The limb an item is: either a loose organ (a new prosthetic), or the top organ of a severed limb.
    /// A hand still on a severed arm does not count, and neither does anything alive.
    /// </summary>
    private bool TryGetLimbRoot(EntityUid item, ProtoId<OrganCategoryPrototype> category, out EntityUid root)
    {
        root = default;

        if (TryComp<OrganComponent>(item, out var loose))
        {
            root = item;
            return loose.Category == category;
        }

        if (!TryComp<BodyComponent>(item, out var severed) || HasComp<MobStateComponent>(item))
            return false;

        foreach (var organ in _body.EnumerateOrgans<OrganComponent>((item, severed)))
        {
            if (organ.Comp1.Category != category
                || TryComp<ChildOrganComponent>(organ.Owner, out var child) && child.Parent != null)
                continue;

            root = organ.Owner;
            return true;
        }

        return false;
    }

    private List<EntityUid> FindLimbs(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        return _body.EnumerateOrgans<OrganComponent>((body, null))
            .Where(organ => organ.Comp1.Category == category)
            .Select(organ => organ.Owner)
            .ToList();
    }

    private void DoLimbAction(
        EntityUid user,
        EntityUid body,
        EntityUid part,
        F14SurgeryPrototype surgery,
        F14SurgeryStepPrototype step)
    {
        switch (step.Action)
        {
            case F14SurgeryAction.RemoveLimb:
                RemoveLimb(user, body, part);
                break;
            case F14SurgeryAction.AttachLimb:
                AttachLimb(user, body, part, surgery);
                break;
            case F14SurgeryAction.SealLimb:
                SealLimb(user, body, surgery);
                break;
        }
    }

    private bool IsLimbActionDone(EntityUid body, EntityUid part, F14SurgeryPrototype surgery, F14SurgeryStepPrototype step)
    {
        if (step.Action == F14SurgeryAction.RemoveLimb)
            return !TryComp<OrganComponent>(part, out var organ) || organ.Body != body;

        if (surgery.MissingLimb is not { } missing)
            return true;

        var limbs = FindLimbs(body, missing);
        if (step.Action == F14SurgeryAction.AttachLimb)
            return limbs.Count > 0;

        return limbs.All(limb => (GetMarks(limb) & F14SurgeryMarks.PartReattached) == 0);
    }

    private void RemoveLimb(EntityUid user, EntityUid body, EntityUid part)
    {
        if (!TryComp<OrganComponent>(part, out var organ) || organ.Body != body || !HasComp<DetachableOrganComponent>(part))
            return;

        var category = organ.Category;
        DropLostSlots(body, part);

        // Takes the organ and everything on it. Whatever a lost hand was holding is dropped by the hands system.
        if (_limbDetach.Detach(part) is not { } severed)
            return;

        _limbMeta.SetEntityName(severed, Name(part));
        _hands.TryPickupAnyHand(user, severed);

        if (category == LimbHeadCategory)
        {
            var bleed = new DamageSpecifier(_proto.Index(LimbBloodloss), HeadLossDamage);
            _damageable.TryChangeDamage(body, bleed, origin: user);
        }
    }

    /// <summary>
    /// As live, gloves, shoes and headgear only come off with the last part that can wear them.
    /// </summary>
    private void DropLostSlots(EntityUid body, EntityUid part)
    {
        var removed = new HashSet<EntityUid> { part };
        removed.UnionWith(_organTree.AllChildren(part).Select(child => child.Owner));

        var lost = SlotFlags.NONE;
        var kept = SlotFlags.NONE;
        foreach (var organ in _body.EnumerateOrgans<OrganComponent>((body, null)))
        {
            if (removed.Contains(organ.Owner))
                lost |= GetCoveringSlots(organ.Owner);
            else
                kept |= GetCoveringSlots(organ.Owner);
        }

        lost &= ~kept & (SlotFlags.GLOVES | SlotFlags.FEET | SlotFlags.HEAD);
        if ((lost & SlotFlags.HEAD) != 0)
            lost |= SlotFlags.EYES | SlotFlags.EARS | SlotFlags.MASK;

        if (lost == SlotFlags.NONE || !_inventory.TryGetContainerSlotEnumerator(body, out var enumerator, lost))
            return;

        while (enumerator.MoveNext(out var slot))
        {
            if (slot.ContainedEntity != null)
                _inventory.TryUnequip(body, slot.ID, silent: true, force: true);
        }
    }

    private void AttachLimb(EntityUid user, EntityUid body, EntityUid part, F14SurgeryPrototype surgery)
    {
        if (surgery.MissingLimb is not { } missing
            || FindLimbs(body, missing).Count > 0
            || !TryFindHeldLimb(user, surgery, out var item)
            || !TryGetLimbRoot(item, missing, out var root)
            || !_containers.TryGetContainer(body, BodyComponent.ContainerID, out var container))
            return;

        // Listed before anything moves.
        var children = _organTree.AllChildren(root).Select(child => child.Owner).ToList();

        // A loose organ may still remember where it was.
        if (HasComp<ChildOrganComponent>(root))
            _organTree.Orphan(root);

        if (!_containers.Insert(root, container, force: true))
        {
            Log.Error($"Could not attach {ToPrettyString(root)} to {ToPrettyString(body)}.");
            return;
        }

        if (HasComp<ParentOrganComponent>(part) && HasComp<ChildOrganComponent>(root))
            _organTree.Relate(part, root);

        foreach (var child in children)
        {
            if (!_containers.Insert(child, container, force: true))
                Log.Error($"Could not attach {ToPrettyString(child)} to {ToPrettyString(body)}.");
        }

        EnsureComp<F14SurgeryPartComponent>(root).Marks |= F14SurgeryMarks.PartReattached;

        // The empty shell of a severed limb.
        if (item != root
            && _containers.TryGetContainer(item, BodyComponent.ContainerID, out var shell)
            && shell.ContainedEntities.Count == 0)
            QueueDel(item);
    }

    private void SealLimb(EntityUid user, EntityUid body, F14SurgeryPrototype surgery)
    {
        if (surgery.MissingLimb is not { } missing)
            return;

        foreach (var limb in FindLimbs(body, missing))
        {
            if (TryComp<F14SurgeryPartComponent>(limb, out var comp))
                comp.Marks &= ~F14SurgeryMarks.PartReattached;
        }

        var healing = new DamageSpecifier();
        foreach (var (type, amount) in ReattachHealing)
        {
            healing.DamageDict[type] = amount;
        }

        _damageable.TryChangeDamage(body, healing, ignoreResistances: true, origin: user);
    }
}
