// #Cythisiax Added - losing an organ on Wizden nubody, reworked from the fork's Shitmed DebrainedSystem.
// AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Medical.OrganLoss;

/// <summary>
/// Body whose brain was taken out: mute, down, not breathing, and not revivable until a brain goes back.
/// Networked so the client does not predict a revive the server refuses.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class F14DebrainedComponent : Component;
