// #Misfits Change /Add:/ Hydra visual status effect
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.DrugEffects;

/// <summary>
///     Status effect marker for the hydra red-screen overlay.
/// </summary>
// #Cythisiax Fixed - networked again: the client overlay checks for this component on the local player
[RegisterComponent, NetworkedComponent]
public sealed partial class HydraTintComponent : Component;
