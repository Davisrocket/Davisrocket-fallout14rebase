// #Cythisiax Added - live fork ranged behaviour: aim lead and spread, giving up on unseen targets, no friendly fire
using System.Numerics;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.NPC.Systems;

public sealed partial class NPCCombatSystem
{
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    /// <summary>
    /// How wide a mob counts when checking if a friend is in the way of a shot.
    /// </summary>
    private const float FriendlyFireRadius = 0.45f;

    private void TickOutOfSight(EntityUid uid, NPCRangedCombatComponent comp, float frameTime)
    {
        comp.OutOfSightTime += frameTime;

        if (comp.OutOfSightTime < comp.LoseTargetDelay)
            return;

        comp.OutOfSightTime = 0f;
        comp.Status = CombatStatus.TargetUnreachable;

        if (TryComp<HTNComponent>(uid, out var htn))
            htn.Blackboard.SetValue(NPCBlackboard.LostTarget, comp.Target);
    }

    private Vector2 LeadTarget(Entity<GunComponent> gun, Vector2 targetPos, Vector2 targetVelocity, float distance)
    {
        // Beams land instantly so there is nothing to lead
        if (TryComp<BatteryAmmoProviderComponent>(gun, out var battery) &&
            _prototypes.TryIndex(battery.Prototype, out var ammo) &&
            ammo.Components.ContainsKey("HitscanAmmo"))
        {
            return targetPos;
        }

        var bulletSpeed = gun.Comp.ProjectileSpeedModified > 0f ? gun.Comp.ProjectileSpeedModified : gun.Comp.ProjectileSpeed;

        if (bulletSpeed <= 0f)
            bulletSpeed = ShootSpeed;

        return targetPos + targetVelocity * distance / bulletSpeed;
    }

    /// <summary>
    /// Spreads the shot a little more the farther away the target is.
    /// </summary>
    private Vector2 SpreadAim(NPCRangedCombatComponent comp, Vector2 from, Vector2 to, float distance)
    {
        if (comp.AimSpreadPerTile <= 0f)
            return to;

        var spread = Angle.FromDegrees(comp.AimSpreadPerTile * distance);
        var jitter = new Angle(_random.NextFloat(-1f, 1f) * spread.Theta);
        return from + jitter.RotateVec(to - from);
    }

    /// <summary>
    /// Is a living friendly mob close to the line from us to where we are shooting.
    /// </summary>
    private bool FriendlyInTheWay(EntityUid shooter, EntityUid target, TransformComponent shooterXform, Vector2 from, Vector2 to)
    {
        var line = to - from;
        var lineLength = line.Length();

        if (lineLength < 0.01f)
            return false;

        var direction = line / lineLength;
        var mapCoords = new MapCoordinates(from, shooterXform.MapID);

        foreach (var friend in _lookup.GetEntitiesInRange<NpcFactionMemberComponent>(mapCoords, lineLength + FriendlyFireRadius, LookupFlags.Dynamic))
        {
            var friendUid = friend.Owner;

            if (friendUid == shooter || friendUid == target)
                continue;

            if (!_npcFaction.IsEntityFriendly(shooter, friendUid) || _mobState.IsDead(friendUid))
                continue;

            var offset = _transform.GetWorldPosition(friendUid) - from;
            var along = Vector2.Dot(offset, direction);

            // Behind us or past the target doesn't matter
            if (along < 0f || along > lineLength)
                continue;

            if ((offset - direction * along).Length() <= FriendlyFireRadius)
                return true;
        }

        return false;
    }
}
