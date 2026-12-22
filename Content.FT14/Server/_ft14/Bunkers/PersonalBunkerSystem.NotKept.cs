// #Cythisiax Added - this whole file. Banned items used to be left out of a bunker save without a word, so people
// only found out when they were gone. The owner now gets told what their bunker won't keep
using System.Linq;
using Robust.Shared.Player;

namespace Content.Server._ft14.Bunkers;

public sealed partial class PersonalBunkerSystem
{
    private const int MaxNotKeptNames = 8;

    /// <summary>
    /// Tells the owner which things in the bunker are left out of the save. Only warns, changes nothing
    /// </summary>
    private void WarnNotKept(Room room, List<EntityUid> belongings, EntityUid grid)
    {
        if (!Exists(room.Owner) || !TryComp<ActorComponent>(room.Owner, out var actor))
            return;

        // only the outermost banned thing is named, not everything inside it
        var names = belongings
            .Where(uid => uid != grid && !TerminatingOrDeleted(uid) && IsRoomBelonging(uid, grid)
                && BannedFromBunker(uid) && !BannedOrInsideBanned(Transform(uid).ParentUid, grid))
            .GroupBy(uid => Name(uid))
            .Select(group => group.Count() > 1 ? $"{group.Key} x{group.Count()}" : group.Key)
            .ToList();
        if (names.Count == 0)
            return;

        var list = string.Join(", ", names.Take(MaxNotKeptNames));
        if (names.Count > MaxNotKeptNames)
            list = $"{list}, ...";

        var text = Loc.GetString("bunker-not-kept", ("items", list));
        Notice(room.Owner, text);
        _chat.DispatchServerMessage(actor.PlayerSession, text);
    }
}
