// #Misfits Change /Add:/ Healing powder visual status effect
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.DrugEffects;

/// <summary>
///     Status effect marker for a mild healing powder haze overlay.
/// </summary>
// #Cythisiax Fixed - networked again: the client overlay checks for this component on the local player
[RegisterComponent, NetworkedComponent]
public sealed partial class HealingPowderHazeComponent : Component;
