// #Cythisiax Added - ported from fork (replaces RobotWeaponPickupBlacklist system)
using Content.Shared.Hands.Components; // #Cythisiax Added - for the hand slot check
using Content.Shared.Item;
using Content.Shared.Silicons.Borgs.Components; // #Cythisiax Added - module hand lookup
using Content.Shared.Whitelist;
using Robust.Shared.Containers; // #Cythisiax Added - for the hand slot check

namespace Content.Shared._ft14.Silicon;

/// <summary>
/// Keeps player robot hands usable for utility items while refusing floor weapons.
/// </summary>
public sealed partial class ItemPickupBlockerSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private Content.Shared.Hands.EntitySystems.SharedHandsSystem _hands = default!; // #Cythisiax Added - hand lookup (HandsComponent.Hands is read-only to us)

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ItemPickupBlockerComponent, PickupAttemptEvent>(OnPickupAttempt);
        // #Cythisiax Added - catches things shoved into hands through the strip menu too, that path skips the pickup check
        SubscribeLocalEvent<ItemPickupBlockerComponent, ContainerIsInsertingAttemptEvent>(OnHandInsertAttempt);
    }

    private void OnPickupAttempt(EntityUid uid, ItemPickupBlockerComponent comp, PickupAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        bool whitelist = comp.WhitelistDefault || _whitelist.IsWhitelistPass(comp.Whitelist, args.Item);

        bool pass = (comp.WhitelistOverridesBlacklist && whitelist) ||
                      (whitelist && !_whitelist.IsWhitelistPass(comp.Blacklist, args.Item)); // #Cythisiax Fixed - Wizden has no IsBlacklistPass; a null list is false, same as the fork

        if (!pass)
            args.Cancel();

    }

    // #Cythisiax Added - same rules as picking up, but for items put straight into a hand. Other slots are left alone
    private void OnHandInsertAttempt(EntityUid uid, ItemPickupBlockerComponent comp, ContainerIsInsertingAttemptEvent args)
    {
        // Wizden hands are containers on the mob named after the hand id
        if (args.Cancelled || !TryComp<HandsComponent>(uid, out var hands) || !_hands.TryGetHand((uid, hands), args.Container.ID, out _))
            return;

        // #Cythisiax Fixed - a borg module's own built in tool goes into its own hand, or integrated guns never appear
        if (IsModuleItemHand(uid, args.Container.ID, args.EntityUid))
            return;

        bool whitelist = comp.WhitelistDefault || _whitelist.IsWhitelistPass(comp.Whitelist, args.EntityUid);
        bool pass = (comp.WhitelistOverridesBlacklist && whitelist) ||
                    (whitelist && !_whitelist.IsWhitelistPass(comp.Blacklist, args.EntityUid));

        if (!pass)
            args.Cancel();
    }

    // #Cythisiax Added - true if this hand was made by an installed borg module for exactly this item
    private bool IsModuleItemHand(EntityUid chassis, string handId, EntityUid item)
    {
        if (!TryComp<BorgChassisComponent>(chassis, out var borg) || Prototype(item)?.ID is not { } itemId)
            return false;

        foreach (var module in borg.ModuleContainer.ContainedEntities)
        {
            if (!TryComp<ItemBorgModuleComponent>(module, out var itemModule))
                continue;

            // Same hand ids as SharedBorgSystem.ProvideItems
            for (var i = 0; i < itemModule.Hands.Count; i++)
            {
                if (handId == $"{GetNetEntity(module)}-hand-{i}")
                    return itemModule.Hands[i].Item?.Id == itemId;
            }
        }

        return false;
    }
}
