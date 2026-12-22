using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._ft14.Fire;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class TileFireComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool ExtinguishInstantly = true;

    [DataField, AutoNetworkedField]
    public float VaporExtinguishSeconds = 2f;

    [DataField, AutoNetworkedField]
    public float FireStacks = 1.5f;

    [DataField, AutoNetworkedField]
    public float StandingDamage = 1f;

    [DataField, AutoNetworkedField]
    public TimeSpan TouchCooldown = TimeSpan.FromSeconds(0.5f);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan SpawnedAt;

    [DataField, AutoNetworkedField]
    public TimeSpan Duration = TimeSpan.FromSeconds(20);

    [DataField, AutoNetworkedField]
    public TimeSpan BigFireDuration = TimeSpan.FromSeconds(0.5f);
}

// #Cythisiax Added - was in the fork's _RMC stub enums
[Serializable, NetSerializable]
public enum TileFireLayers : byte
{
    Base,
}

[Serializable, NetSerializable]
public enum TileFireVisuals : byte
{
    One,
    Two,
    Three,
    Four,
}
