// #Cythisiax Added - fork NPC AI (keep distance, flee, reload, heal): HTN classes in _ft14; Wizden's HTN finds them by reflection
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.Preconditions;
using Content.Server.NPC.HTN.PrimitiveTasks;
using System.Threading;
using System.Threading.Tasks;
using Content.Shared.Medical.Healing; // #Cythisiax Edited - Wizden moved HealingComponent to Shared
using Content.Shared.Inventory;
using Content.Shared.Interaction.Events;
using Robust.Shared.Timing;

namespace Content.Server._ft14.NPC.HTN;

/// <summary>
/// #Cythisiax Added - the mob uses a healing item (like a stimpak) it is carrying on itself.
/// Fails right away if it carries nothing it can use, so the plan moves on to the next branch.
/// It stops early if an enemy gets close, because the heal breaks when you move anyway.
/// </summary>
public sealed partial class HealSelfOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const string HealEndKey = "HealEndTime";
    private const string HealCooldownKey = "HealCooldownEnd";

    /// <summary>
    /// How long we stand there for the heal to finish, in seconds.
    /// </summary>
    [DataField]
    public float HealWait = 4f;

    /// <summary>
    /// How long before this mob will try healing again, in seconds.
    /// </summary>
    [DataField]
    public float Cooldown = 12f;

    /// <summary>
    /// Blackboard key for how close an enemy can be before we give up healing.
    /// </summary>
    [DataField]
    public string SafeRangeKey = "HealSafeRange";

    public override async Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        if (blackboard.TryGetValue<TimeSpan>(HealCooldownKey, out var cooldownEnd, _entManager) &&
            _timing.CurTime < cooldownEnd)
            return (false, null);

        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        return (FindHealingItem(owner) != null, null);
    }

    public override void Startup(NPCBlackboard blackboard)
    {
        base.Startup(blackboard);
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        blackboard.SetValue(HealEndKey, _timing.CurTime + TimeSpan.FromSeconds(HealWait));
        blackboard.SetValue(HealCooldownKey, _timing.CurTime + TimeSpan.FromSeconds(Cooldown));

        if (FindHealingItem(owner) is not { } item)
            return;

        // Same thing that happens when a player uses the item in their hand. It heals whoever used it.
        var use = new UseInHandEvent(owner);
        _entManager.EventBus.RaiseLocalEvent(item, use);
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        base.Update(blackboard, frameTime);
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        var range = blackboard.GetValueOrDefault<float>(SafeRangeKey, _entManager);

        if (range <= 0f)
            range = 3f;

        if (NpcHelpers.AnyLivingHostile(_entManager, owner, range))
            return HTNOperatorStatus.Failed;

        if (!blackboard.TryGetValue<TimeSpan>(HealEndKey, out var end, _entManager))
            return HTNOperatorStatus.Failed;

        return _timing.CurTime < end ? HTNOperatorStatus.Continuing : HTNOperatorStatus.Finished;
    }

    public override void TaskShutdown(NPCBlackboard blackboard, HTNOperatorStatus status)
    {
        base.TaskShutdown(blackboard, status);
        blackboard.Remove<TimeSpan>(HealEndKey);
    }

    private EntityUid? FindHealingItem(EntityUid owner)
    {
        foreach (var item in _entManager.System<InventorySystem>().GetHandOrInventoryEntities(owner))
        {
            if (_entManager.HasComponent<HealingComponent>(item))
                return item;
        }

        return null;
    }
}
