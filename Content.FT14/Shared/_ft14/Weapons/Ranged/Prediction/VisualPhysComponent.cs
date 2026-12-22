// #Cythisiax Added - marker for client-only visual entities (spent casings) that keep their physics running on the
// client between server updates. The old fork kept a server copy of this so the server could read the YAML; here it is
// one shared component, the server never spawns anything that has it.

using Robust.Shared.Map;

namespace Content.Shared._ft14.Weapons.Ranged.Prediction;

[RegisterComponent]
public sealed partial class VisualPhysComponent : Component
{
    /// <summary>Where the entity was before the physics step, put back after a replayed step.</summary>
    [DataField]
    public EntityCoordinates Coords = EntityCoordinates.Invalid;
}
