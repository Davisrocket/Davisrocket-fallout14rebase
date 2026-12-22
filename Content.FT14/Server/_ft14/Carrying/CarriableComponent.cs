// #Cythisiax Added - ported from fork Content.Server/Carrying/CarriableComponent.cs
namespace Content.Server._ft14.Carrying;

/// <summary>
/// Marks an entity that can be picked up and carried over a carrier's shoulder.
/// </summary>
[RegisterComponent]
public sealed partial class CarriableComponent : Component
{
    /// <summary>
    /// Number of free hands required to carry the entity.
    /// </summary>
    [DataField]
    public int FreeHandsRequired = 2;

    /// <summary>
    /// Base duration (in seconds) of the pickup do-after, before the mass ratio is applied.
    /// </summary>
    [DataField]
    public float PickupDuration = 3;

    /// <summary>
    /// True while a pickup do-after is in progress, so a second pickup cannot be started.
    /// </summary>
    public bool PickupInProgress;
}
