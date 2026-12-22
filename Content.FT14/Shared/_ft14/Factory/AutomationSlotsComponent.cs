// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Factory/AutomationSlotsComponent.cs
// SPDX-License-Identifier: AGPL-3.0-or-later
// Adapted from Goob Station / Trauma Station

using Content.Shared._ft14.Factory.Slots;

namespace Content.Shared._ft14.Factory;

[RegisterComponent, NetworkedComponent]
public sealed partial class AutomationSlotsComponent : Component
{
    [DataField(required: true)]
    public List<AutomationSlot> Slots = new();
}
