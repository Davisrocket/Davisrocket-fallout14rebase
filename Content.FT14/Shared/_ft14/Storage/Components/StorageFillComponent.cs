// #Cythisiax Added - ported from fork Content.Shared/Storage/Components/StorageFillComponent.cs
// Data only: the crate/loot contents list used by the requisitions crate tooltips and the YAML fills.
// The map-init fill itself (fork StorageSystem.Fill) is not ported yet.
using Content.Shared.Storage;
using Robust.Shared.GameStates;

namespace Content.Shared.Storage.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class StorageFillComponent : Component
{
    [DataField("contents")] public List<EntitySpawnEntry> Contents = new();

    /// <summary>
    /// Whether the contents should be generated when the entity is map-initialized.
    /// </summary>
    [DataField("fillOnMapInit")]
    public bool FillOnMapInit = true;
}
