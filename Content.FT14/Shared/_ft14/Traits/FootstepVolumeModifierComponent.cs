// #Cythisiax Added - ported from fork Content.Shared/Traits/Assorted/Components/FootstepVolumeModifierComponent.cs
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Traits;

/// <summary>
///     This is used for any trait that modifies footstep volumes.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FootstepVolumeModifierComponent : Component
{
    /// <summary>
    ///     What to add to the volume of sprinting, in terms of decibels.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SprintVolumeModifier;

    /// <summary>
    ///     What to add to the volume of walking, in terms of decibels.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WalkVolumeModifier;

    [DataField, AutoNetworkedField]
    public float ClothVolumeModifier;
}
