// #Cythisiax Added - fork port (fork Content.Server/_Misfits/FactionAnnounce/FactionAnnounceSystem.cs).
// Faction-targeted admin announcements. Wizden's AdminAnnounceEui only knows Station/Server, so the EUI hands
// the faction cases to TryHandleAnnounce below.
using Content.Server.Chat.Systems;
using Content.Shared.Administration;
using Content.Shared.NPC.Components;
using Robust.Shared.Player;

namespace Content.Server._ft14.FactionAnnounce;

/// <summary>
///     Builds a <see cref="Filter"/> of connected players by NPC faction and sends admin announcements to them only.
/// </summary>
public sealed partial class FactionAnnounceSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;

    /// <summary>
    ///     Filter of every connected player whose pawn has <see cref="NpcFactionMemberComponent"/> containing the faction id.
    /// </summary>
    public Filter BuildFactionFilter(string npcFactionId)
    {
        var filter = Filter.Empty();

        var query = EntityQueryEnumerator<NpcFactionMemberComponent, ActorComponent>();
        while (query.MoveNext(out _, out var factionComp, out var actor))
        {
            foreach (var f in factionComp.Factions)
            {
                if (f.Id == npcFactionId)
                {
                    filter.AddPlayer(actor.PlayerSession);
                    break;
                }
            }
        }

        return filter;
    }

    /// <summary>
    ///     Handles the fork's faction announce types. Returns false if the type is not a faction type.
    /// </summary>
    public bool TryHandleAnnounce(AdminAnnounceType type, string message, string sender)
    {
        string factionId;
        Color color;
        switch (type)
        {
            case AdminAnnounceType.FactionLegion:
                factionId = "CaesarLegion";
                color = Color.DarkRed;
                break;
            case AdminAnnounceType.FactionNCR:
                factionId = "NCR";
                color = new Color(0xFB, 0xC0, 0x2D);
                break;
            case AdminAnnounceType.FactionBOS:
                factionId = "BrotherhoodOfSteel";
                color = new Color(0x3B, 0x72, 0xBF);
                break;
            case AdminAnnounceType.FactionEnclave:
                factionId = "Enclave";
                color = new Color(0xC6, 0xCF, 0x00);
                break;
            default:
                return false;
        }

        var filter = BuildFactionFilter(factionId);
        _chat.DispatchFilteredAnnouncement(filter, message, sender: sender, colorOverride: color);
        return true;
    }
}
