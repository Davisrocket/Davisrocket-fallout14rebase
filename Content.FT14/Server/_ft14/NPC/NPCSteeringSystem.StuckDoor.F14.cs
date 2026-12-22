// #Cythisiax Added - lets smashing NPCs notice a door that will not open for them
using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;

namespace Content.Server.NPC.Systems;

public sealed partial class NPCSteeringSystem
{
    [Dependency] private SharedDoorSystem _door = default!;

    /// <summary>
    /// #Cythisiax Added - a closed door a non-prying smasher can't open. Activating it would loop forever,
    /// or hand-pry it if it is unpowered.
    /// </summary>
    private bool IsDoorStuck(EntityUid uid, NPCSteeringComponent component, EntityUid door)
    {
        return (component.Flags & (PathFlags.Smashing | PathFlags.Prying)) == PathFlags.Smashing &&
               _doorQuery.TryComp(door, out var comp) &&
               comp.State is DoorState.Closed or DoorState.Denying &&
               !_door.CanOpen(door, comp, uid);
    }
}
