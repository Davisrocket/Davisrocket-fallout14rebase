using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Vehicles;

/// <summary>
/// Engine, horn, handling and rider visuals for keyed land vehicles.
/// Sits on top of the normal vehicle, strap and key components, which do the actual driving.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(LandVehicleSystem))]
public sealed partial class LandVehicleComponent : Component
{
    /// <summary>
    /// True while the key is in and nothing else stops the engine.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool EngineRunning;

    /// <summary>
    /// Horn the rider can sound. No horn button without it.
    /// </summary>
    [DataField]
    public SoundSpecifier? HornSound;

    [DataField]
    public EntProtoId HornAction = "ActionLandVehicleHorn";

    [ViewVariables]
    public EntityUid? HornActionEntity;

    /// <summary>
    /// How much harder the vehicle brakes with no input than it slows while driving.
    /// </summary>
    [DataField]
    public float BrakeModifier = 1f;

    /// <summary>
    /// Draw the ridden vehicle over its rider instead of under them.
    /// </summary>
    [DataField]
    public bool DrawOverRider;

    /// <summary>
    /// Spawned on the vehicle while it is ridden, to draw the parts that go in front of the rider.
    /// </summary>
    [DataField]
    public EntProtoId? OverlayPrototype;

    [ViewVariables]
    public EntityUid? Overlay;

    /// <summary>
    /// Client only: draw depth to restore on dismount.
    /// </summary>
    [ViewVariables]
    [Access(Other = AccessPermissions.ReadWrite)]
    public int? OriginalDrawDepth;
}
