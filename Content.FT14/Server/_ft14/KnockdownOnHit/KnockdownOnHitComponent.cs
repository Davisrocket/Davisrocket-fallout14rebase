namespace Content.Server._ft14.KnockdownOnHit;

/// <summary>
/// Knocks down the first mob hit by a melee attack from this item.
/// </summary>
[RegisterComponent]
public sealed partial class KnockdownOnHitComponent : Component
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Whether the knocked down target drops the items it is holding.
    /// </summary>
    [DataField]
    public bool DropHeldItems;

    [DataField]
    public bool RefreshDuration = true;
}

/// <summary>
/// Raised by a system that wants to stop a <see cref="KnockdownOnHitComponent"/> from knocking down.
/// </summary>
[ByRefEvent]
public record struct KnockdownOnHitAttemptEvent(bool Cancelled);
