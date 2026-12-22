using Content.Server._ft14.Spawner.EntitySystems;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Spawner.Components;

[RegisterComponent, Access(typeof(RespawnSpawnerSystem))]
public sealed partial class RespawnSpawnerMarkerComponent : Component
{
    [DataField("runtimePrototype")]
    public EntProtoId RuntimePrototype = "NcRespawnSpawnerRuntime";
}
