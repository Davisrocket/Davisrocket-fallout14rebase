// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - EE had PressureImmunityComponent; Wizden drives barotrauma immunity through
// RefreshPressureImmunityEvent, so this marker answers that event (see PressureImmunitySystem).

using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Atmos;

/// <summary>Makes the entity immune to high and low pressure damage while present.</summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PressureImmunityComponent : Component;
