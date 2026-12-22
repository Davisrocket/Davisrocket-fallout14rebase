using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ItemToggleThrowingAngle;

/// <summary>
///   Changes the throwing angle and spin of an item when it is toggled.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ItemToggleThrowingAngleComponent : Component
{
    /// <summary>
    ///   Item's throwing spin status when activated.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool? ActivatedAngularVelocity;

    /// <summary>
    ///   Item's angle when activated.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Angle? ActivatedAngle;

    /// <summary>
    ///   Item's throwing spin status when deactivated.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool? DeactivatedAngularVelocity;

    /// <summary>
    ///   Item's angle when deactivated.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Angle? DeactivatedAngle;

    /// <summary>
    ///   When this is true, adds the ThrowingAngle component on activation
    ///   and deletes it on deactivation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool DeleteOnDeactivate;
}
