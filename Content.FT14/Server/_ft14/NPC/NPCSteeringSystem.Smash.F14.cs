// #Cythisiax Added - NPC obstacle smashing, moved out of Wizden's NPCSteeringSystem.Obstacles.cs unchanged
using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Shared.CombatMode;

namespace Content.Server.NPC.Systems;

public sealed partial class NPCSteeringSystem
{
    // #Cythisiax Added - moved out of TryHandleFlags so locked doors can use it too
    private bool HasDestructible(HashSet<EntityUid> obstacles)
    {
        foreach (var ent in obstacles)
        {
            if (_destructibleQuery.HasComponent(ent))
                return true;
        }

        return false;
    }

    // #Cythisiax Added - Wizden's smash branch, moved out of TryHandleFlags so locked doors can use it too
    private SteeringObstacleStatus TrySmashObstacles(EntityUid uid, NPCSteeringComponent component, HashSet<EntityUid> obstacles)
    {
        if ((component.Flags & PathFlags.Smashing) == 0x0 ||
            !TryComp<CombatModeComponent>(uid, out var combatMode))
            return SteeringObstacleStatus.Failed;

        // #Cythisiax Fixed - TryGetWeapon says no while a gun is held, fall back to the mob's own fists or claws (as in the fork)
        if (!_melee.TryGetWeapon(uid, out var weaponUid, out var weaponComp))
        {
            if (!TryComp(uid, out weaponComp))
                return SteeringObstacleStatus.Failed;

            weaponUid = uid;
        }

        // #Cythisiax Fixed - between swings the mob keeps waiting; failing here dropped the whole path after one hit
        if (weaponComp.NextAttack > _timing.CurTime)
            return SteeringObstacleStatus.Continuing;

        _combat.SetInCombatMode(uid, true, combatMode);

        var attackResult = false;
        foreach (var ent in obstacles)
        {
            if (!_destructibleQuery.HasComponent(ent) ||
                !_interaction.InRangeUnobstructed(uid, ent, weaponComp.Range))
                continue;

            if (_melee.AttemptLightAttack(uid, weaponUid, weaponComp, ent))
            {
                attackResult = true;
                break;
            }
        }

        _combat.SetInCombatMode(uid, false, combatMode);

        // Blocked or the likes?
        return attackResult ? SteeringObstacleStatus.Continuing : SteeringObstacleStatus.Failed;
    }
}
