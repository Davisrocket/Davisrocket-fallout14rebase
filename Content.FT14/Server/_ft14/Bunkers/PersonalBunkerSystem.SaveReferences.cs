// #Cythisiax Added - this whole file. Bunker saves leave out banned items and anything not in the bunker. When a
// shelf, dresser or box held two or more of those, or a lever was linked to two or more of them, each one got
// written down as "invalid", and the second "invalid" crashed the save. The whole bunker save then failed every
// time, so nothing put in the bunker since its last good save was kept and stuff looked like it vanished.
// This takes those dead references off just for the save and puts them right back after
using Content.Shared.DeviceLinking.Systems;
using System.Linq;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Components;
using Content.Shared.Storage;

namespace Content.Server._ft14.Bunkers;

public sealed partial class PersonalBunkerSystem
{
    [Dependency] private DeviceLinkSystem _deviceLink = default!;

    // bunkers whose last save didn't work. They stay loaded so nothing in them is lost
    private readonly HashSet<Room> _failedSaves = new();
    // #Cythisiax Added - when an empty bunker that failed to save may try again, so it doesn't retry every 2 seconds
    private readonly Dictionary<Room, TimeSpan> _saveRetryAfter = new();
    private static readonly TimeSpan SaveRetryDelay = TimeSpan.FromMinutes(5);
    // #Cythisiax Added - when each bunker last saved with nobody inside, so unloading it right after doesn't save it twice
    private readonly Dictionary<Room, TimeSpan> _savedWhileEmpty = new();

    /// <summary>
    /// Takes off every storage slot and device link that points at something this save leaves out. Call what it
    /// hands back once the save is done to put them all back
    /// </summary>
    private Action DropMissingReferences(List<EntityUid> belongings, EntityUid grid)
    {
        // the same check the save itself uses to decide what gets kept
        var kept = new HashSet<EntityUid>();
        foreach (var uid in belongings)
        {
            // #Cythisiax Fixed - stuff that got deleted right before the save crashed this check and the whole bunker didn't save
            if (TerminatingOrDeleted(uid))
                continue;
            if (IsRoomBelonging(uid, grid) && !BannedOrInsideBanned(uid, grid))
                kept.Add(uid);
        }

        var slots = new List<(StorageComponent Storage, EntityUid Item, ItemStorageLocation Spot)>();
        // Wizden keeps the links a lever or button has to each sink in LinkedPorts, and a device's incoming
        // sources in LinkedSources. Only LinkedPorts is saved, but both are taken off and put back together
        // #Cythisiax Edited - both components are write-restricted to Wizden's DeviceLinkSystem: links are cut and
        // remade through it (source, sink, links)
        var cut = new List<(EntityUid Source, EntityUid Sink, List<DeviceLink> Links)>();

        foreach (var uid in kept)
        {
            if (TryComp<StorageComponent>(uid, out var storage))
            {
                foreach (var (item, spot) in storage.StoredItems.ToArray())
                {
                    if (kept.Contains(item))
                        continue;
                    storage.StoredItems.Remove(item);
                    slots.Add((storage, item, spot));
                }
            }

            if (TryComp<DeviceLinkSourceComponent>(uid, out var source))
            {
                foreach (var sink in source.LinkedPorts.Keys.ToArray())
                {
                    if (kept.Contains(sink))
                        continue;
                    cut.Add((uid, sink, _deviceLink.GetLinks((uid, source), sink).ToList()));
                    _deviceLink.RemoveSinkFromSource((uid, source), sink);
                }
            }

            if (TryComp<DeviceLinkSinkComponent>(uid, out var input))
            {
                foreach (var linked in input.LinkedSources.ToArray())
                {
                    if (kept.Contains(linked))
                        continue;
                    cut.Add((linked, uid, _deviceLink.GetLinks(linked, uid).ToList()));
                    _deviceLink.RemoveSinkFromSource(linked, (uid, input));
                }
            }
        }

        return () =>
        {
            foreach (var (storage, item, spot) in slots)
                storage.StoredItems[item] = spot;
            foreach (var (source, sink, links) in cut)
            {
                if (!TerminatingOrDeleted(source) && !TerminatingOrDeleted(sink))
                    _deviceLink.SaveLinks(null, source, sink, links);
            }
        };
    }
}
