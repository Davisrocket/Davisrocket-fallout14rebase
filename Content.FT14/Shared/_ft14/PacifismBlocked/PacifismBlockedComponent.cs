using Robust.Shared.GameStates;

namespace Content.Shared._ft14.PacifismBlocked;

/// <summary>
/// Marks an item that a pacified player may not throw (for example a grenade that is armed in hand).
/// Consumed by <see cref="PacifismBlockedSystem"/> through the Wizden AttemptPacifiedThrowEvent.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PacifismBlockedComponent : Component;
