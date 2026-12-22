// #Cythisiax Added - moved out of Wizden's MobCollisionSystem.cs unchanged
using System.Numerics;
using Content.Shared.CCVar;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Player;

namespace Content.Server.Movement.Systems;

public sealed partial class MobCollisionSystem
{
    // #Cythisiax Added - whether any mob touching this one is actually moving
    private bool TouchingMovingMob(EntityUid uid)
    {
        var contacts = Physics.GetContacts(uid);
        while (contacts.MoveNext(out var contact))
        {
            if (!contact.IsTouching)
                continue;

            var other = contact.OtherEnt(uid);
            if (MobQuery.HasComp(other)
                && PhysicsQuery.TryComp(other, out var otherPhysics)
                && otherPhysics.LinearVelocity != Vector2.Zero)
            {
                return true;
            }
        }

        return false;
    }
}
