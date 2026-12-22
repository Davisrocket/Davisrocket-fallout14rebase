// #Cythisiax Added - ported from fork Content.Server/NPC/Systems/NPCJukeSystem.cs (ranged retreat block)
using System.Numerics;
using Content.Server.NPC.Components;
using Content.Server.NPC.Events;
using Content.Shared.NPC; // #Cythisiax Added - SharedNPCSteeringSystem lives here

namespace Content.Server.NPC.Systems;

public sealed partial class NPCJukeSystem
{
    /// <summary>
    /// Backs a ranged NPC away from its target when the target is within <see cref="NPCJukeComponent.RetreatDistance"/>.
    /// </summary>
    private void RetreatRanged(EntityUid uid, NPCJukeComponent component, NPCRangedCombatComponent ranged, ref NPCSteeringEvent args)
    {
        if (!ranged.Target.IsValid())
            return;

        var enemyDirection = _transform.GetWorldPosition(ranged.Target) - args.WorldPosition;
        var distance = enemyDirection.Length();

        if (distance <= 0f || distance > component.RetreatDistance)
            return;

        enemyDirection = args.OffsetRotation.RotateVec(enemyDirection);
        var norm = enemyDirection.Normalized();

        for (var i = 0; i < SharedNPCSteeringSystem.InterestDirections; i++)
        {
            var result = -Vector2.Dot(norm, NPCSteeringSystem.Directions[i]);

            if (result < 0f)
                continue;

            args.Steering.Interest[i] = MathF.Max(args.Steering.Interest[i], result);
        }

        args.Steering.CanSeek = false;
    }
}
