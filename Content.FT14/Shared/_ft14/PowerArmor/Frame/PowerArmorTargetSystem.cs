// #Cythisiax Added - NPC targeting of piloted power armour. The frame stands in the world, the mob that counts is inside it.
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Translates between a power armour frame and its pilot for NPC AI. While piloted the frame carries the pilot's
/// factions and is the thing to attack; the pilot's own mob state says whether it is still worth attacking.
/// </summary>
public sealed partial class PowerArmorTargetSystem : EntitySystem
{
    /// <summary>The mob behind a target: the pilot of a piloted frame, otherwise the target itself.</summary>
    public EntityUid Occupant(EntityUid target)
    {
        if (!HasComp<PowerArmorFrameComponent>(target))
            return target;

        var query = EntityQueryEnumerator<PowerArmorPilotComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pilot, out var xform))
        {
            if (pilot.Frame == target && xform.ParentUid == target)
                return uid;
        }

        return target;
    }

    /// <summary>What can be attacked: the frame of a mob sitting in power armour, otherwise the target itself.</summary>
    public EntityUid Exposed(EntityUid target)
    {
        return IsHiddenPilot(target) ? Comp<PowerArmorPilotComponent>(target).Frame!.Value : target;
    }

    /// <summary>True for a mob sitting inside a power armour frame, which cannot be attacked directly.</summary>
    public bool IsHiddenPilot(EntityUid target)
    {
        return TryComp<PowerArmorPilotComponent>(target, out var pilot) &&
               pilot.Frame is { } frame &&
               Transform(target).ParentUid == frame;
    }

    /// <summary>
    /// The state NPC combat should go by. An empty frame and a mob hidden in a frame both count as dead,
    /// so attackers drop them and pick again. False for things that have no state at all.
    /// </summary>
    public bool TryGetTargetState(EntityUid target, out MobState state)
    {
        state = MobState.Dead;

        if (IsHiddenPilot(target))
            return true;

        var mob = Occupant(target);

        if (TryComp<MobStateComponent>(mob, out var mobState))
        {
            state = mobState.CurrentState;
            return true;
        }

        return HasComp<PowerArmorFrameComponent>(target);
    }
}
