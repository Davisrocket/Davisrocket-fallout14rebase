// #Cythisiax Added - ported from fork Content.Server/Carrying/CarryingComponent.cs
namespace Content.Server._ft14.Carrying;

/// <summary>
/// Added to an entity while they are carrying someone.
/// </summary>
[RegisterComponent]
public sealed partial class CarryingComponent : Component
{
    public EntityUid Carried = default!;
}
