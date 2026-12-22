// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (c) 2026 CatoChristopherMrow
// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevelBuilding/ZLevelWallSupportComponent.cs @ 6b9050983c; see ATTRIBUTION.md
// Namespace moved from Content.Shared.CMU14.ZLevelBuilding into the z-level port; the rest of CMU's building system is not ported.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.ZLevels.Building;

/// <summary>
/// Marks a wall as vertical support for the z-level directly above it. Z-physics treats the top of an anchored
/// wall as something to stand on, and enclosure checks treat it as a room bound.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ZLevelWallSupportComponent : Component
{
    /// <summary>Fixed Manhattan reach projected onto the level above a wall.</summary>
    public const int CantileverSpan = 3;
}

/// <summary>A wall's anchored support changed; consumers snapshot its location before teardown completes.</summary>
/// <remarks>
/// #Cythisiax Added - was declared in CMU's Content.Server ZLevelSupportSystem; moved to shared next to the component.
/// </remarks>
[ByRefEvent]
public readonly record struct ZLevelSupportChangedEvent(EntityUid Support);
