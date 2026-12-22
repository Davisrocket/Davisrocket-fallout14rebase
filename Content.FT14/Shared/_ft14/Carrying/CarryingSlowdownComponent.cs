// #Cythisiax Added - ported from fork Content.Shared/Carrying/CarryingSlowdownComponent.cs
using Robust.Shared.Analyzers;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Carrying;

/// <summary>
/// Applied to a carrier while they hold someone, scaling their walk and sprint speed.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(CarryingSlowdownSystem))]
public sealed partial class CarryingSlowdownComponent : Component
{
    [DataField(required: true)]
    public float WalkModifier = 1.0f;

    [DataField(required: true)]
    public float SprintModifier = 1.0f;
}

[Serializable, NetSerializable]
public sealed class CarryingSlowdownComponentState : ComponentState
{
    public float WalkModifier;
    public float SprintModifier;

    public CarryingSlowdownComponentState(float walkModifier, float sprintModifier)
    {
        WalkModifier = walkModifier;
        SprintModifier = sprintModifier;
    }
}
