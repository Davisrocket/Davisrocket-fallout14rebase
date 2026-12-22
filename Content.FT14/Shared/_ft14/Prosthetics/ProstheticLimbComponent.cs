// #Misfits Add - Gameplay penalties supplied by installed prosthetic hands and feet.
// #Cythisiax Edited - on a nubody organ (hand or foot organ) instead of an EE body part.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Prosthetics;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ProstheticLimbComponent : Component
{
    /// <summary>
    /// Multiplier applied to melee damage while this hand is installed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MeleeDamageModifier = 1f;

    /// <summary>
    /// Multiplier applied to walking and sprinting while this foot is installed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MovementSpeedModifier = 1f;
}
