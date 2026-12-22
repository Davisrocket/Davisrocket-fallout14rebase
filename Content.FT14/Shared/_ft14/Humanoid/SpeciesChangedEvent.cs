// #Cythisiax Added - Wizden has no "species changed" event; raised from HumanoidProfileSystem.ApplyProfileTo
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Humanoid;

/// <summary>
/// Raised on a humanoid when a profile applied to it swaps its species, for example the FEV serum
/// turning someone into a super mutant. Not raised when the species stays the same.
/// </summary>
[ByRefEvent]
public readonly record struct SpeciesChangedEvent(ProtoId<SpeciesPrototype> OldSpecies, ProtoId<SpeciesPrototype> NewSpecies);
