using Robust.Shared.GameStates;

namespace Content.Shared._ft14.NPC.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FollowerCommanderComponent : Component
{
    [DataField]
    public int InnateFollowerCapacity;

    [DataField, AutoNetworkedField]
    public int FollowerCount;

    public EntityUid? LastKnownGrid;

    public float GridTeleportAccumulator;

    public const float GridTeleportDelaySeconds = 3f;
}
