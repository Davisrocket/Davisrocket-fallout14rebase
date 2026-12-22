// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUZFallingComponent.cs @ 6b9050983c; see ATTRIBUTION.md
using Content.Shared._ft14.ZLevels.Core.EntitySystems;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ZLevels.Core.Components;

/// <summary>
/// Temporary marker for entities currently being processed by the server-side Z transition controller.
/// </summary>
[RegisterComponent, NetworkedComponent, UnsavedComponent, Access(typeof(CMUSharedZLevelsSystem))]
public sealed partial class CMUZFallingComponent : Component;
