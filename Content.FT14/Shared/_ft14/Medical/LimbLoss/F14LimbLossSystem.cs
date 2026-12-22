// #Cythisiax Added - losing limbs on Wizden nubody, reworked from the fork's Shitmed leg handling and missing-part
// equipment block (SharedBodySystem). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Targeting;
using Content.Shared.Body;
using Content.Shared.Buckle.Components;
using Content.Shared.Gravity;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Medical.LimbLoss;

/// <summary>
/// A body without all its legs falls, cannot stand and is slower. Gloves, shoes and headgear cannot go on a body that
/// has lost every part they sit on.
/// </summary>
/// <remarks>
/// Only parts listed in the body's <see cref="InitialBodyComponent"/> can be lost, so mobs that never had them are left
/// alone. Organ events only note which body changed. The server looks at it on the next update, so a part swapped in
/// place leaves no trace and a body that is being gibbed or deleted gets nothing.
/// </remarks>
public sealed partial class F14LimbLossSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    private static readonly ProtoId<OrganCategoryPrototype> Head = "Head";
    private static readonly ProtoId<OrganCategoryPrototype>[] Legs = ["LegLeft", "LegRight"];
    private static readonly ProtoId<OrganCategoryPrototype>[] Hands = ["HandLeft", "HandRight"];
    private static readonly ProtoId<OrganCategoryPrototype>[] Feet = ["FootLeft", "FootRight"];

    private const SlotFlags HeadSlots = SlotFlags.HEAD | SlotFlags.EYES | SlotFlags.EARS | SlotFlags.MASK;

    // With no legs at all the share would be nothing, and a downed person still has to be able to crawl.
    private const float LeglessSpeed = 0.25f;

    private readonly HashSet<EntityUid> _changed = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InitialBodyComponent, OrganInsertedIntoEvent>(OnOrganInserted);
        SubscribeLocalEvent<InitialBodyComponent, OrganRemovedFromEvent>(OnOrganRemoved);
        SubscribeLocalEvent<InitialBodyComponent, F14LimbDisabledChangedEvent>(OnLimbDisabled);

        SubscribeLocalEvent<F14LimbLossComponent, StandAttemptEvent>(OnStandAttempt);
        SubscribeLocalEvent<F14LimbLossComponent, StandUpAttemptEvent>(OnStandUpAttempt);
        SubscribeLocalEvent<F14LimbLossComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<F14LimbLossComponent, IsEquippingTargetAttemptEvent>(OnEquipAttempt);
    }

    private void OnOrganInserted(Entity<InitialBodyComponent> body, ref OrganInsertedIntoEvent args)
    {
        // Spawning bodies pass through here: only a body already missing something has anything to get back.
        if (_net.IsServer && HasComp<F14LimbLossComponent>(body))
            _changed.Add(body);
    }

    private void OnOrganRemoved(Entity<InitialBodyComponent> body, ref OrganRemovedFromEvent args)
    {
        if (_net.IsServer && !TerminatingOrDeleted(body))
            _changed.Add(body);
    }

    private void OnLimbDisabled(Entity<InitialBodyComponent> body, ref F14LimbDisabledChangedEvent args)
    {
        if (_net.IsServer)
            _changed.Add(body);
    }

    private void OnStandAttempt(Entity<F14LimbLossComponent> ent, ref StandAttemptEvent args)
    {
        if (ent.Comp.MissingLegs > 0)
            args.Cancel();
    }

    private void OnStandUpAttempt(Entity<F14LimbLossComponent> ent, ref StandUpAttemptEvent args)
    {
        if (ent.Comp.MissingLegs <= 0)
            return;

        args.Cancelled = true;
        args.Autostand = false;
    }

    private void OnRefreshSpeed(Entity<F14LimbLossComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.MissingLegs <= 0)
            return;

        var left = ent.Comp.RequiredLegs - ent.Comp.MissingLegs;
        args.ModifySpeed(left > 0 ? (float) left / ent.Comp.RequiredLegs : LeglessSpeed);
    }

    private void OnEquipAttempt(Entity<F14LimbLossComponent> ent, ref IsEquippingTargetAttemptEvent args)
    {
        if ((args.SlotFlags & ent.Comp.BlockedSlots) != 0)
            args.Cancel();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        foreach (var body in _changed)
        {
            if (!TerminatingOrDeleted(body) && !EntityManager.IsQueuedForDeletion(body))
                Evaluate(body);
        }

        _changed.Clear();

        // Chairs, carrying, cryo pods and weightlessness all stand people up or end the knockdown on their own.
        var query = EntityQueryEnumerator<F14LimbLossComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.MissingLegs > 0)
                KeepDown(uid);
        }
    }

    private void Evaluate(EntityUid body)
    {
        if (!TryComp<InitialBodyComponent>(body, out var initial))
            return;

        // Read through a local: the access analyzer only allows reads of InitialBodyComponent.
        var built = initial.Organs;

        var present = new HashSet<ProtoId<OrganCategoryPrototype>>();
        foreach (var organ in _body.EnumerateOrgans<OrganComponent>((body, null)))
        {
            if (organ.Comp1.Category is not { } category)
                continue;

            // A leg too hurt to walk on is as good as gone. Hurt hands and feet can still wear things.
            if (Array.IndexOf(Legs, category) >= 0 && HasComp<F14LimbDisabledComponent>(organ))
                continue;

            present.Add(category);
        }

        var requiredLegs = 0;
        var missingLegs = 0;
        foreach (var leg in Legs)
        {
            if (!built.ContainsKey(leg))
                continue;

            requiredLegs++;
            if (!present.Contains(leg))
                missingLegs++;
        }

        var blocked = SlotFlags.NONE;
        if (LostAll(Hands))
            blocked |= SlotFlags.GLOVES;
        if (LostAll(Feet))
            blocked |= SlotFlags.FEET;
        if (built.ContainsKey(Head) && !present.Contains(Head))
            blocked |= HeadSlots;

        TryComp<F14LimbLossComponent>(body, out var comp);
        var oldMissing = comp?.MissingLegs ?? 0;
        var oldBlocked = comp?.BlockedSlots ?? SlotFlags.NONE;

        if (missingLegs == 0 && blocked == SlotFlags.NONE)
        {
            if (comp == null)
                return;

            comp.MissingLegs = 0;
            RemComp<F14LimbLossComponent>(body);
        }
        else
        {
            comp ??= EnsureComp<F14LimbLossComponent>(body);
            comp.RequiredLegs = requiredLegs;
            comp.MissingLegs = missingLegs;
            comp.BlockedSlots = blocked;
            Dirty(body, comp);
        }

        DropFrom(body, blocked & ~oldBlocked);

        if (missingLegs != oldMissing)
            _movement.RefreshMovementSpeedModifiers(body);

        // Losing a leg knocks you over and empties your hands, even if you already stood on one.
        if (missingLegs > oldMissing)
            Fall(body, true);
        else if (missingLegs == 0 && oldMissing > 0)
            GetUp(body);

        return;

        bool LostAll(ProtoId<OrganCategoryPrototype>[] categories)
        {
            var had = false;
            foreach (var category in categories)
            {
                if (present.Contains(category))
                    return false;

                had |= built.ContainsKey(category);
            }

            return had;
        }
    }

    private void DropFrom(EntityUid body, SlotFlags slots)
    {
        if (slots == SlotFlags.NONE || !_inventory.TryGetContainerSlotEnumerator(body, out var enumerator, slots))
            return;

        var worn = new List<string>();
        while (enumerator.NextItem(out _, out var slot))
        {
            worn.Add(slot.Name);
        }

        foreach (var slot in worn)
        {
            _inventory.TryUnequip(body, slot, silent: true, force: true);
        }
    }

    private void Fall(EntityUid body, bool drop)
    {
        // The dead and dying are on the floor already. They start crawling once they come round.
        if (!HasComp<StandingStateComponent>(body) || _mobState.IsIncapacitated(body))
            return;

        // Crawlers go into Wizden's knockdown so they can crawl. It does not put a buckled person on the floor.
        if (TryComp<CrawlerComponent>(body, out var crawler))
            _stun.TryCrawling((body, crawler), autoStand: false, drop: drop, force: true);
        else
            _standing.Down(body, dropHeldItems: drop);
    }

    private void KeepDown(EntityUid body)
    {
        if (_mobState.IsIncapacitated(body)
            || TryComp<BuckleComponent>(body, out var buckle) && buckle.Buckled
            || _container.IsEntityInContainer(body)
            || _gravity.IsWeightless(body))
            return;

        if (HasComp<CrawlerComponent>(body) && !HasComp<KnockedDownComponent>(body))
            Fall(body, false);
        else if (!_standing.IsDown(body))
            _standing.Down(body, playSound: false, dropHeldItems: false);
    }

    private void GetUp(EntityUid body)
    {
        // A knocked down person gets up the usual way, anyone else is just stood up.
        if (TryComp<KnockedDownComponent>(body, out var knocked))
            _stun.SetAutoStand((body, knocked), true);
        else
            _standing.Stand(body);
    }
}
