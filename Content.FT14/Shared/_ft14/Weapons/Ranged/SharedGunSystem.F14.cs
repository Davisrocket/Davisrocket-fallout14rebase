// #Cythisiax Added - moved out of Wizden's SharedGunSystem.cs unchanged
using System.Numerics;
using Content.Shared.Physics;
using Robust.Shared.Map;

namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    // #Cythisiax Added - moves the shot start to the barrel tip of the held gun
    // falls back to the old spot if we don't know the gun or a wall sits between you and the tip,
    // so nobody can poke a barrel through a wall and shoot from the other side
    private EntityCoordinates GetMuzzleCoordinates(EntityUid user, EntityUid gunUid, EntityCoordinates from, EntityCoordinates to)
    {
        var fromMap = TransformSystem.ToMapCoordinates(from);
        var toMap = TransformSystem.ToMapCoordinates(to);

        if (fromMap.MapId != toMap.MapId || fromMap.MapId == MapId.Nullspace)
            return from;

        var aim = (toMap.Position - fromMap.Position).ToAngle();

        // the server doesn't know the camera turn so both sides use none, keeps prediction matching
        if (!_muzzleTip.TryGetTip(gunUid, aim, Angle.Zero, out var holder, out var offset, out _, out _) || holder != user)
            return from;

        var tip = new MapCoordinates(fromMap.Position + offset, fromMap.MapId);

        // #Cythisiax Fixed - shots flew backwards when the cursor was closer than the barrel tip (or the tip sat past it
        // on the first volley): the direction is worked out from tip to cursor, so it flipped. Keep the old start then.
        // #Cythisiax Fixed - point blank shots: the barrel tip sat past (or inside) anything standing next to you, so the
        // bullet spawned beyond the target and could not hit it. Keep the body start unless the cursor is over 1 tile past the tip.
        // Also never trust a tip further than 0.8 tiles from the body (bad facing/lag mismatch put beams far off while moving).
        var aimDir = (toMap.Position - fromMap.Position);
        if (aimDir == Vector2.Zero || Vector2.Dot(toMap.Position - tip.Position, aimDir) <= 1.0f * aimDir.Length())
            return from;

        if (offset.Length() > _muzzleTip.MaxTipDistance(user)) // #Cythisiax Edited - a power armour frame draws the gun bigger, so its tip sits further out
            return from;

        // checkAccess stays true here so Wizden actually runs the wall ray check
        // #Cythisiax Edited - BulletImpassable added so a mob standing between you and the tip also blocks the muzzle shift
        if (!_interaction.InRangeUnobstructed(fromMap, tip, offset.Length() + 0.05f, CollisionGroup.Impassable | CollisionGroup.BulletImpassable,
                e => e == user || e == gunUid || _paFrame.IsOwnFrame(user, e), checkAccess: true)) // #Cythisiax Edited - the pilot's own power armour frame does not block the barrel
        {
            return from;
        }

        // offset is in world terms, so go through map coordinates in case the grid is turned
        return TransformSystem.ToCoordinates((from.EntityId, null), tip);
    }
}
