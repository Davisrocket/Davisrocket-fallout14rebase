using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._ft14.Storage;

/// <summary>
/// Marks entities whose timed despawn should pause while they are stored in entity storage.
/// </summary>
[RegisterComponent]
public sealed partial class PauseTimedDespawnInEntityStorageComponent : Component
{
    [DataField]
    public float? PausedLifetime;
}