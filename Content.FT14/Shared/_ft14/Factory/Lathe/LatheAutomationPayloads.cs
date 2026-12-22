// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Factory/Lathe (fork used a string dictionary NetworkPayload; Wizden needs typed payloads)
// SPDX-License-Identifier: AGPL-3.0-or-later
// Adapted from Goob Station / Trauma Station

using Content.Shared.DeviceLinking.Payloads;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Factory.Lathe;

/// <summary>
/// Signal payload that sets the recipe a lathe will print. Null resets it.
/// </summary>
public partial record struct LatheRecipePayload : ISignalNetworkPayload
{
    [DataField]
    public ProtoId<LatheRecipePrototype>? Recipe;
}

/// <summary>
/// Signal payload that sets how many copies a lathe prints per trigger.
/// </summary>
public partial record struct LatheQuantityPayload : ISignalNetworkPayload
{
    [DataField]
    public int Quantity = 1;
}
