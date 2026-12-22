using System.Numerics;
using Content.Shared.CCVar;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Player;

namespace Content.Server.Movement.Systems;

public sealed partial class MobCollisionSystem : SharedMobCollisionSystem
{
    [Dependency] private EntityQuery<ActorComponent> _actorQuery = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MobCollisionComponent, MobCollisionMessage>(OnServerMobCollision);
    }

    private void OnServerMobCollision(Entity<MobCollisionComponent> ent, ref MobCollisionMessage args)
    {
        MoveMob((ent.Owner, ent.Comp, Transform(ent.Owner)), args.Direction, args.SpeedModifier);
    }

    public override void Update(float frameTime)
    {
        if (!CfgManager.GetCVar(CCVars.MovementMobPushing))
            return;

        var query = EntityQueryEnumerator<MobCollisionComponent>();

        while (query.MoveNext(out var uid, out var comp))
        {
            if (_actorQuery.HasComp(uid) || !PhysicsQuery.TryComp(uid, out var physics))
                continue;

            // #Cythisiax Added - two mobs standing still don't shove each other anymore. Herds and crowds kept
            // pushing each other every tick so their bodies never got to sleep. Anything walking into them still shoves.
            if (physics.LinearVelocity == Vector2.Zero && !TouchingMovingMob(uid))
                continue;

            HandleCollisions((uid, comp, physics), frameTime);
        }

        base.Update(frameTime);
    }

    protected override void RaiseCollisionEvent(EntityUid uid, Vector2 direction, float speedMod)
    {
        RaiseLocalEvent(uid, new MobCollisionMessage()
        {
            Direction = direction,
            SpeedModifier = speedMod,
        });
    }
}
