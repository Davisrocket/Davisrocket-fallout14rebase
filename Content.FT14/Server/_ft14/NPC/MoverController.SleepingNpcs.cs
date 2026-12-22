// #Cythisiax Added - Takes sleeping mobs out of the movement loop. Wizden marks every mob that can move as an active
// mover, so thousands of mobs asleep far from any player still had their movement worked out every tick.
// A mob without the awake flag (ActiveNPC) loses that marker and gets it back when it wakes, is possessed or gets ridden.
// Being shoved still works: floor friction slows down anything that isn't in the movement loop.

using Content.Server.NPC.HTN;
using Content.Shared.Movement.Components;
using Content.Shared.NPC;
using Robust.Shared.Player;

namespace Content.Server.Physics.Controllers;

public sealed partial class MoverController
{
    [Dependency] private EntityQuery<HTNComponent> _htnQuery = default!;
    [Dependency] private EntityQuery<ActiveNPCComponent> _awakeNpcQuery = default!;

    private void InitializeSleepingNpcs()
    {
        // the flag itself and not the sleep and wake calls, because mounts set it directly
        SubscribeLocalEvent<ActiveNPCComponent, ComponentStartup>(OnNpcAwake);
        SubscribeLocalEvent<ActiveNPCComponent, ComponentShutdown>(OnNpcAsleep);
    }

    private void OnNpcAwake(Entity<ActiveNPCComponent> ent, ref ComponentStartup args)
    {
        if (MoverQuery.TryComp(ent, out var mover))
            UpdateMoverStatus((ent, mover));
    }

    private void OnNpcAsleep(Entity<ActiveNPCComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent) && MoverQuery.TryComp(ent, out var mover))
            UpdateMoverStatus((ent, mover));
    }

    /// <summary>
    /// True for an AI mob that isn't awake, has no player in it and isn't being moved by someone else, like a rider.
    /// </summary>
    private bool IsSleepingNpc(EntityUid uid)
    {
        // the AI being taken off (a mob turned into a player character) is not sleeping
        if (!_htnQuery.TryComp(uid, out var htn) || htn.LifeStage > ComponentLifeStage.Running)
            return false;

        if (_awakeNpcQuery.TryComp(uid, out var awake) && awake.LifeStage <= ComponentLifeStage.Running)
            return false;

        if (_npcActorQuery.HasComp(uid))
            return false;

        return !RelayTargetQuery.TryComp(uid, out var relay)
               || relay.LifeStage > ComponentLifeStage.Running
               || !Exists(relay.Source);
    }
}
