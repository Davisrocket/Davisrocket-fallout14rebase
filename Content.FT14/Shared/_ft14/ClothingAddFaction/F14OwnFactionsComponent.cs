// #Cythisiax Added - factions a player has from their job, so taking off an ID never removes them (issue 151)
using Content.Shared.NPC.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.NPC.Components.Faction;

/// <summary>
/// Factions the wearer's job grants. Set by the server at spawn.
/// </summary>
[RegisterComponent]
public sealed partial class F14OwnFactionsComponent : Component
{
    [DataField]
    public HashSet<ProtoId<NpcFactionPrototype>> Factions = new();
}
