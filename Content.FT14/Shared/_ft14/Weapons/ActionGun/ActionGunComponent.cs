// #Cythisiax Added - ported from fork Content.Shared/Weapons/Ranged/Components/ActionGunComponent.cs (Wizden dropped
// ActionGun); robot chassis weapons such as the Assaultron head laser fire through an action.
using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Weapons.ActionGun;

/// <summary>
/// Lets you shoot a gun using an action.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(ActionGunSystem))]
public sealed partial class ActionGunComponent : Component
{
    /// <summary>
    /// Action to create, must use <see cref="ActionGunShootEvent"/>.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Action = string.Empty;

    [DataField]
    public EntityUid? ActionEntity;

    /// <summary>
    /// Prototype of gun entity to spawn.
    /// Deleted when this component is removed.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId GunProto = string.Empty;

    [DataField]
    public EntityUid? Gun;
}

/// <summary>
/// Action event for <see cref="ActionGunComponent"/> to shoot at a position.
/// </summary>
public sealed partial class ActionGunShootEvent : WorldTargetActionEvent;

/// <summary>
/// #Cythisiax Added - cooldown to put on an action gun action once the use has finished.
/// </summary>
[RegisterComponent, Access(typeof(ActionGunSystem))]
public sealed partial class ActionGunPendingCooldownComponent : Component
{
    [ViewVariables]
    public TimeSpan Start;

    [ViewVariables]
    public TimeSpan End;
}
