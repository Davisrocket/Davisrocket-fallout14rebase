// #Cythisiax Added - takes a lathe recipe's item costs from the lathe's storage.
using System.Linq;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared.Lathe;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Lathe;

public sealed partial class LatheRecipeRequirementsSystem : EntitySystem
{
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private StackSystem _stack = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LatheComponent, LatheQueueAttemptEvent>(OnQueueAttempt);
        SubscribeLocalEvent<LatheComponent, LatheRefundEvent>(OnRefund);
    }

    private void OnQueueAttempt(Entity<LatheComponent> ent, ref LatheQueueAttemptEvent args)
    {
        if (args.Cancelled || args.Recipe.Items.Count == 0)
            return;

        var missing = new List<string>();
        foreach (var (item, amount) in args.Recipe.Items)
        {
            var shortBy = (long) amount * args.Quantity - CountStored(ent, item);
            if (shortBy > 0)
                missing.Add(Loc.GetString("lathe-recipe-item-entry", ("amount", shortBy), ("item", ProtoMan.Index(item).Name)));
        }

        if (missing.Count > 0)
        {
            args.Cancelled = true;
            if (args.Actor is { } user)
                _popup.PopupEntity(Loc.GetString("lathe-recipe-missing-items", ("items", string.Join(", ", missing))), ent, user);
            return;
        }

        foreach (var (item, amount) in args.Recipe.Items)
        {
            TakeStored(ent, item, amount * args.Quantity);
        }
    }

    private void OnRefund(Entity<LatheComponent> ent, ref LatheRefundEvent args)
    {
        var coordinates = Transform(ent).Coordinates;

        foreach (var (item, amount) in args.Recipe.Items)
        {
            var left = amount * args.Quantity;
            while (left > 0)
            {
                var spawned = Spawn(item, coordinates);
                if (!TryComp<StackComponent>(spawned, out var stack))
                {
                    left--;
                    continue;
                }

                var count = Math.Min(left, _stack.GetMaxCount(stack));
                _stack.SetCount((spawned, stack), count);
                left -= count;
            }
        }
    }

    /// <summary>
    /// Whether a stored entity pays for the given item: the same prototype, or a stack of the same type.
    /// </summary>
    private bool Matches(EntityUid stored, EntProtoId item)
    {
        if (MetaData(stored).EntityPrototype?.ID == item.Id)
            return true;

        return TryComp<StackComponent>(stored, out var stack)
               && ProtoMan.Index(item).TryComp<StackComponent>(out var wanted, EntityManager.ComponentFactory)
               && stack.StackTypeId == wanted.StackTypeId;
    }

    private int CountStored(EntityUid lathe, EntProtoId item)
    {
        if (!TryComp<StorageComponent>(lathe, out var storage))
            return 0;

        var count = 0;
        foreach (var stored in storage.Container.ContainedEntities)
        {
            if (Matches(stored, item))
                count += CompOrNull<StackComponent>(stored)?.Count ?? 1;
        }

        return count;
    }

    private void TakeStored(EntityUid lathe, EntProtoId item, int amount)
    {
        if (!TryComp<StorageComponent>(lathe, out var storage))
            return;

        foreach (var stored in storage.Container.ContainedEntities.ToArray())
        {
            if (amount <= 0)
                return;

            if (!Matches(stored, item))
                continue;

            if (TryComp<StackComponent>(stored, out var stack))
            {
                var take = Math.Min(amount, stack.Count);
                if (_stack.TryUse((stored, stack), take))
                    amount -= take;
            }
            else
            {
                // Deleted right away so a second request in the same tick cannot count it again.
                Del(stored);
                amount--;
            }
        }
    }
}
