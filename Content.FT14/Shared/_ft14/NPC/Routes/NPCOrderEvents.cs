// #Cythisiax Added - messages for admins clicking AI mobs around as an aghost
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.NPC.Routes;

/// <summary>
/// The admin picked these mobs with a click or a drag box and wants to give them orders.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderSelectRequestEvent : EntityEventArgs
{
    public List<NetEntity> Mobs;

    public NPCOrderSelectRequestEvent(List<NetEntity> mobs)
    {
        Mobs = mobs;
    }
}

/// <summary>
/// The admin sent the picked mobs somewhere. Each mob gets its own spot so a group lands spread out.
/// With append on the spots go on the end of their current paths instead of replacing them.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderMoveRequestEvent : EntityEventArgs
{
    public List<NetEntity> Mobs;
    public List<NetCoordinates> Targets;
    public bool Append;

    public NPCOrderMoveRequestEvent(List<NetEntity> mobs, List<NetCoordinates> targets, bool append)
    {
        Mobs = mobs;
        Targets = targets;
        Append = append;
    }
}

/// <summary>
/// The admin right clicked a mob, player or object, so all the picked mobs go attack it.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderAttackRequestEvent : EntityEventArgs
{
    public List<NetEntity> Mobs;
    public NetEntity Target;

    public NPCOrderAttackRequestEvent(List<NetEntity> mobs, NetEntity target)
    {
        Mobs = mobs;
        Target = target;
    }
}

/// <summary>
/// The admin Alt right clicked something, so all the picked mobs follow it around.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderFollowRequestEvent : EntityEventArgs
{
    public List<NetEntity> Mobs;
    public NetEntity Target;

    public NPCOrderFollowRequestEvent(List<NetEntity> mobs, NetEntity target)
    {
        Mobs = mobs;
        Target = target;
    }
}

/// <summary>
/// The admin let go of these mobs, so the server can stop sending them to the admin from far away.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderReleaseRequestEvent : EntityEventArgs
{
    public List<NetEntity> Mobs;

    public NPCOrderReleaseRequestEvent(List<NetEntity> mobs)
    {
        Mobs = mobs;
    }
}

/// <summary>
/// The admin right clicked one of the picked mobs, so all the picked mobs drop their paths.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderClearRequestEvent : EntityEventArgs
{
    public List<NetEntity> Mobs;

    public NPCOrderClearRequestEvent(List<NetEntity> mobs)
    {
        Mobs = mobs;
    }
}

/// <summary>
/// One mob's answer. Not ok means it isn't an AI mob and the admin's client lets go of it.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderMobState
{
    public NetEntity Mob;
    public bool Ok;
    public List<NetCoordinates> Path;

    /// <summary>
    /// What the mob was told to attack, if anything.
    /// </summary>
    public NetEntity? Attack;

    /// <summary>
    /// What the mob was told to follow, if anything.
    /// </summary>
    public NetEntity? Follow;

    public NPCOrderMobState(NetEntity mob, bool ok, List<NetCoordinates> path, NetEntity? attack = null, NetEntity? follow = null)
    {
        Mob = mob;
        Ok = ok;
        Path = path;
        Attack = attack;
        Follow = follow;
    }
}

/// <summary>
/// Server answer telling the admin's client which mobs can take orders and what path each has left.
/// </summary>
[Serializable, NetSerializable]
public sealed class NPCOrderStateEvent : EntityEventArgs
{
    public List<NPCOrderMobState> Mobs;

    public NPCOrderStateEvent(List<NPCOrderMobState> mobs)
    {
        Mobs = mobs;
    }
}
