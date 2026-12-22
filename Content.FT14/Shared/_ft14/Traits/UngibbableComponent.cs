// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Traits/UngibbableComponent.cs. The fork returned early from
// DestructibleSystem for such entities; Wizden has a hook for this (DestructionAttemptEvent), see UngibbableSystem.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Traits;

/// <summary>
/// The entity cannot be destroyed, so it cannot be gibbed by damage thresholds.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class UngibbableComponent : Component;
