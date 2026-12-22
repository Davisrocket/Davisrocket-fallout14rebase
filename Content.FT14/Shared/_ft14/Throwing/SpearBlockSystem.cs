using Robust.Shared.Prototypes;
// #Misfits Change Add: Handles deflection of thrown Spear-tagged weapons (spears, javelins, polearms)
// by entities wearing or holding items with SpearBlockComponent (shields, power armor).
//
// Mirrors ReflectSystem's ReflectUserComponent propagation pattern.
// #Cythisiax Edited - on Wizden the spear drops at the blocker's feet; it no longer embeds into the shield.
// If no blocking item is found as an entity, the spear falls to the ground instead.
// Chat narration is handled server-side by SpearBlockChatSystem via SpearBlockedEvent.
using Content.Shared._ft14.Throwing.Components;
using Content.Shared.Hands;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Projectiles;
using Content.Shared.Tag;
using Content.Shared.Throwing;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Throwing;

public sealed partial class SpearBlockSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> SpearTag = "Spear"; // #Cythisiax Edited - RA0033: no literal tag ids
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private InventorySystem _inventorySystem = default!;
    [Dependency] private TagSystem _tagSystem = default!;
    [Dependency] private SharedProjectileSystem _projectile = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Propagate SpearBlockUserComponent to the equipee when a SpearBlock item is worn or held.
        SubscribeLocalEvent<SpearBlockComponent, GotEquippedEvent>(OnSpearBlockEquipped);
        SubscribeLocalEvent<SpearBlockComponent, GotUnequippedEvent>(OnSpearBlockUnequipped);
        SubscribeLocalEvent<SpearBlockComponent, GotEquippedHandEvent>(OnSpearBlockHandEquipped);
        SubscribeLocalEvent<SpearBlockComponent, GotUnequippedHandEvent>(OnSpearBlockHandUnequipped);

        // Handle incoming thrown polearms on entities that carry a SpearBlock item.
        SubscribeLocalEvent<SpearBlockUserComponent, ThrowHitByEvent>(OnSpearHitUser); // Wizden's by-ref event
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // #Cythisiax Edited - Wizden embeds the spear into the mob during ThrowDoHitEvent, which cannot be cancelled.
        // A blocked spear is marked in OnSpearHitUser and pulled back out here, a tick later, so it drops at the
        // blocker's feet instead of sticking in them.
        var query = EntityQueryEnumerator<SpearBlockCleanupComponent, EmbeddableProjectileComponent>();
        while (query.MoveNext(out var uid, out _, out var embeddable))
        {
            if (embeddable.EmbeddedIntoUid != null)
                _projectile.EmbedDetach(uid, embeddable);
            RemCompDeferred<SpearBlockCleanupComponent>(uid);
        }
    }

    // --- Equipment event handlers (mirror of ReflectSystem pattern) ---

    private void OnSpearBlockEquipped(EntityUid uid, SpearBlockComponent comp, GotEquippedEvent args)
    {
        if (_gameTiming.ApplyingState)
            return;
        EnsureComp<SpearBlockUserComponent>(args.EquipTarget); // #Cythisiax Edited - Wizden name
    }

    private void OnSpearBlockUnequipped(EntityUid uid, SpearBlockComponent comp, GotUnequippedEvent args)
    {
        RefreshSpearBlockUser(args.EquipTarget, uid); // #Cythisiax Edited - Wizden name
    }

    private void OnSpearBlockHandEquipped(EntityUid uid, SpearBlockComponent comp, GotEquippedHandEvent args)
    {
        if (_gameTiming.ApplyingState)
            return;
        EnsureComp<SpearBlockUserComponent>(args.User);
    }

    private void OnSpearBlockHandUnequipped(EntityUid uid, SpearBlockComponent comp, GotUnequippedHandEvent args)
    {
        RefreshSpearBlockUser(args.User, uid);
    }

    /// <summary>
    /// Removes SpearBlockUserComponent from <paramref name="user"/> unless another equipped item
    /// (other than <paramref name="excluding"/>) still provides SpearBlockComponent.
    /// </summary>
    private void RefreshSpearBlockUser(EntityUid user, EntityUid excluding)
    {
        if (!HasComp<SpearBlockUserComponent>(user))
            return;

        foreach (var ent in _inventorySystem.GetHandOrInventoryEntities(user, SlotFlags.All & ~SlotFlags.POCKET))
        {
            if (ent != excluding && HasComp<SpearBlockComponent>(ent))
                return; // Another item still provides the block.
        }

        RemCompDeferred<SpearBlockUserComponent>(user);
    }

    // --- Deflection handler ---

    private void OnSpearHitUser(EntityUid uid, SpearBlockUserComponent comp, ref ThrowHitByEvent args)
    {
        // Only block Spear-tagged thrown items (spears, javelins, polearms).
        if (!_tagSystem.HasTag(args.Thrown, SpearTag))
            return;

        // Find the first equipped item providing SpearBlockComponent (shield or PA suit).
        EntityUid? blockEntity = null;
        foreach (var ent in _inventorySystem.GetHandOrInventoryEntities(uid, SlotFlags.All & ~SlotFlags.POCKET))
        {
            if (HasComp<SpearBlockComponent>(ent))
            {
                blockEntity = ent;
                break;
            }
        }

        if (_netManager.IsServer)
        {
            // #Cythisiax Edited - the spear is pulled out of the mob next tick and drops at their feet (see Update).
            // EE embedded it into the shield instead; Wizden's EmbedAttach is private and an item held in a hand
            // or worn is inside a container, so the spear would vanish with it.
            if (TryComp<EmbeddableProjectileComponent>(args.Thrown, out var embeddable) && embeddable.EmbedOnThrow)
                EnsureComp<SpearBlockCleanupComponent>(args.Thrown);
        }

        if (!_netManager.IsServer)
            return;

        // Raise server-side event — SpearBlockChatSystem sends the bystander emote.
        var ev = new SpearBlockedEvent(uid, args.Thrown, args.Component.Thrower, blockEntity); // #Cythisiax Edited - Wizden's event carries the thrower on the component
        RaiseLocalEvent(uid, ref ev);
    }
}
