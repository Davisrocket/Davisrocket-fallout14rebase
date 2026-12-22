// #Misfits Add - Marker component for entities spawned through the Persistent Entity Spawn Menu.
// Stores the unique persistence ID used to match rows in the persistent_entity database table.
using Robust.Shared.GameObjects;

namespace Content.Shared._ft14.PersistentSpawn;

/// <summary>
/// Attached to every entity spawned via the Persistent Entity Spawn Menu.
/// Contains the unique persistence key so the server system can remove
/// the database record when the entity is erased through either spawn panel.
/// </summary>
[RegisterComponent]
public sealed partial class MisfitsPersistentEntityComponent : Component
{
    /// <summary>Unique ID matching the database persistence record.</summary>
    [DataField]
    public string PersistenceId { get; set; } = string.Empty;
}
