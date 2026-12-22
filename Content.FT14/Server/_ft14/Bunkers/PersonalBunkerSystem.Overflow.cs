// #Cythisiax Added - this whole file. A bunker over its item limit used to fail its save completely, so it went
// back to its last good save and the owner lost everything since then without being told. Now the save keeps
// items up to the limit and only leaves out the newest extras, and the owner gets told how many didn't fit
using System.Linq;
using Content.Server.Chat.Managers;
using Robust.Shared.Player;

namespace Content.Server._ft14.Bunkers;

public sealed partial class PersonalBunkerSystem
{
    [Dependency] private IChatManager _chat = default!; // #Cythisiax Fixed - no readonly on [Dependency] (RA0051)

    // stuff the save in progress leaves out because the bunker is over its limit, along with what's inside it
    private HashSet<EntityUid>? _savingLeftOut;

    /// <summary>
    /// Picks what to leave out of a save that's over the limit. Built furniture is kept first, then older stuff, going by when it was
    /// spawned, so whatever got added most recently is what doesn't make it. Something inside a box only stays if
    /// the box stays too, so nothing ends up floating loose in the save.
    /// </summary>
    private HashSet<EntityUid> PickLeftOut(List<EntityUid> belongings, EntityUid grid, int limit)
    {
        var budget = Math.Max(limit - 1, 0); // the grid itself takes one spot
        var kept = belongings.Where(uid => uid != grid && !TerminatingOrDeleted(uid))
            // #Cythisiax Fixed - built things like workbenches are kept first, so going over the limit only drops loose items (issue 220)
            .OrderBy(uid => Transform(uid).Anchored ? 0 : 1)
            .ThenBy(uid => uid)
            .Take(budget)
            .ToHashSet();

        // drop anything whose box, shelf or holder didn't make the cut
        var cut = new List<EntityUid>();
        foreach (var uid in kept)
        {
            var parent = Transform(uid).ParentUid;
            for (var depth = 0; depth < 128 && parent.IsValid() && parent != grid; depth++)
            {
                if (!kept.Contains(parent))
                {
                    cut.Add(uid);
                    break;
                }
                parent = Transform(parent).ParentUid;
            }
        }
        kept.ExceptWith(cut);

        return belongings.Where(uid => uid != grid && !kept.Contains(uid)).ToHashSet();
    }

    /// <summary>
    /// Tells the owner, wherever they are, that their bunker is too full and how much didn't get saved.
    /// </summary>
    private void WarnOverflow(Room room, int leftOut, int limit)
    {
        if (leftOut <= 0 || !Exists(room.Owner))
            return;

        var text = Loc.GetString("bunker-over-item-limit", ("limit", limit), ("lost", leftOut));
        Notice(room.Owner, text);
        if (TryComp<ActorComponent>(room.Owner, out var actor))
            _chat.DispatchServerMessage(actor.PlayerSession, text);
    }
}
