// SPDX-License-Identifier: AGPL-3.0-only
// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/Components/CMUWalkingLedgeGuardComponent.cs @ 6b9050983c; see ATTRIBUTION.md
namespace Content.Shared._ft14.ZLevels.Core.Components;

/// <summary>
/// While its owner is walking, stops voluntary movement from carrying it off a tile with no
/// standable ground, and makes it immovable to mob pushes while it is at such an edge.
/// </summary>
[RegisterComponent]
public sealed partial class CMUWalkingLedgeGuardComponent : Component;
