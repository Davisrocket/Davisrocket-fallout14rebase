// #Cythisiax Added - fork NPC AI (keep distance, flee, reload, heal): HTN classes in _ft14; Wizden's HTN finds them by reflection
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.Preconditions;
using Content.Server.NPC.HTN.PrimitiveTasks;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._ft14.NPC.HTN;

/// <summary>
/// #Cythisiax Added - the mob stops and reloads its empty gun. Takes ReloadTime seconds from the blackboard.
/// Works for guns that hold their own rounds and for guns with a magazine in them.
/// It fails right away for self charging guns, energy guns and anything else it doesn't know how to reload,
/// so the plan falls through to the next branch (melee or running away).
/// Set ReloadTime to 0 on a mob to stop it from ever reloading.
/// </summary>
public sealed partial class ReloadGunOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const string ReloadEndKey = "ReloadEndTime";
    private const string MagazineSlotId = "gun_magazine";

    [DataField]
    public string TimeKey = "ReloadTime";

    public override async Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        if (blackboard.GetValueOrDefault<float>(TimeKey, _entManager) <= 0f)
            return (false, null);

        if (!_entManager.System<GunSystem>().TryGetGun(owner, out var gun))
            return (false, null);
        var gunUid = gun.Owner;

        return (CanReload(gunUid), null);
    }

    public override void Startup(NPCBlackboard blackboard)
    {
        base.Startup(blackboard);
        var time = blackboard.GetValueOrDefault<float>(TimeKey, _entManager);
        blackboard.SetValue(ReloadEndKey, _timing.CurTime + TimeSpan.FromSeconds(time));
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        base.Update(blackboard, frameTime);

        if (!blackboard.TryGetValue<TimeSpan>(ReloadEndKey, out var end, _entManager))
            return HTNOperatorStatus.Failed;

        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        var gunSystem = _entManager.System<GunSystem>();

        if (!gunSystem.TryGetGun(owner, out var gun))
            return HTNOperatorStatus.Failed;
        var gunUid = gun.Owner;

        // Someone got close so stop reloading and let the plan fall through to melee
        var safeRange = blackboard.GetValueOrDefault<float>("HealSafeRange", _entManager);

        if (safeRange > 0f && NpcHelpers.AnyLivingHostile(_entManager, owner, safeRange))
            return HTNOperatorStatus.Failed;

        if (_timing.CurTime < end)
            return HTNOperatorStatus.Continuing;

        return Refill(owner, gunUid, gunSystem) ? HTNOperatorStatus.Finished : HTNOperatorStatus.Failed;
    }

    public override void TaskShutdown(NPCBlackboard blackboard, HTNOperatorStatus status)
    {
        base.TaskShutdown(blackboard, status);
        blackboard.Remove<TimeSpan>(ReloadEndKey);
    }

    private bool CanReload(EntityUid gunUid)
    {
        // Self charging guns sort themselves out, nothing for us to do.
        if (_entManager.HasComponent<RechargeBasicEntityAmmoComponent>(gunUid) ||
            _entManager.HasComponent<RechargeCycleAmmoComponent>(gunUid) ||
            _entManager.HasComponent<BatteryAmmoProviderComponent>(gunUid))
            return false;

        if (_entManager.HasComponent<BallisticAmmoProviderComponent>(gunUid))
            return true;

        return GetMagazine(gunUid) != null;
    }

    private EntityUid? GetMagazine(EntityUid gunUid)
    {
        if (!_entManager.HasComponent<MagazineAmmoProviderComponent>(gunUid) &&
            !_entManager.HasComponent<ChamberMagazineAmmoProviderComponent>(gunUid))
            return null;

        if (!_entManager.System<SharedContainerSystem>().TryGetContainer(gunUid, MagazineSlotId, out var container) ||
            container is not ContainerSlot slot ||
            slot.ContainedEntity is not { } magazine ||
            !_entManager.HasComponent<BallisticAmmoProviderComponent>(magazine))
            return null;

        return magazine;
    }

    private bool Refill(EntityUid owner, EntityUid gunUid, GunSystem gunSystem)
    {
        var filled = false;

        if (_entManager.TryGetComponent<BallisticAmmoProviderComponent>(gunUid, out var direct))
        {
            FillBallistic(gunUid, direct, gunSystem);
            filled = true;
        }
        else if (GetMagazine(gunUid) is { } magazine &&
                 _entManager.TryGetComponent<BallisticAmmoProviderComponent>(magazine, out var magAmmo))
        {
            FillBallistic(magazine, magAmmo, gunSystem);
            filled = true;
        }

        if (!filled)
            return false;

        // A gun with a chamber needs a round racked in or it still won't fire.
        if (_entManager.HasComponent<ChamberMagazineAmmoProviderComponent>(gunUid) &&
            gunSystem.GetChamberEntity(gunUid) == null)
        {
            var rack = new UseInHandEvent(owner);
            _entManager.EventBus.RaiseLocalEvent(gunUid, rack);
        }

        return true;
    }

    private void FillBallistic(EntityUid uid, BallisticAmmoProviderComponent comp, GunSystem gunSystem)
    {
        // #Cythisiax Edited - Wizden: rounds already spawned sit in the container; fill the rest through the gun system
        var spawned = comp.Container.ContainedEntities.Count;
        gunSystem.SetBallisticUnspawned((uid, comp), System.Math.Max(0, comp.Capacity - spawned));
        gunSystem.UpdateBallisticAppearance((uid, comp));
    }
}
