using Content.Server._ft14.Spawner.EntitySystems;

namespace Content.Server._ft14.Spawner.Components;

[RegisterComponent, Access(typeof(RespawnSpawnerSystem))]
public sealed partial class SpawnedByRespawnSpawnerComponent : Component
{
    [ViewVariables]
    public EntityUid Spawner;
}
