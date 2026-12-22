// #Cythisiax Added - marks a level that only holds the upper floors of tall buildings (the fork's MZInteriorLevel, on the CMU z-levels)
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ZLevels.Core.Components;

/// <summary>
/// Put on the map entity of a level that only holds the upper floors of tall buildings.
/// The sky view looks straight through these levels down to the open ground, and vertibirds
/// climb past them to the sky instead of stopping in a building's second storey.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CMUZLevelInteriorComponent : Component;
