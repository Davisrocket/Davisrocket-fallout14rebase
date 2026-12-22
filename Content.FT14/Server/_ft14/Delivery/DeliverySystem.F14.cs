// #Cythisiax Added - fork mail teleporters drop parcels for their own faction
using System.Diagnostics.CodeAnalysis;
using Content.Server._ft14.Delivery;
using Content.Shared.Delivery;
using Content.Shared.StationRecords;
using Robust.Shared.Random;

namespace Content.Server.Delivery;

public sealed partial class DeliverySystem
{
    // set only while a fork teleporter is spawning its parcels, so their map init picks from its faction
    private F14MailDropComponent? _f14MailDrop;

    private void DropF14Mail(Entity<DeliverySpawnerComponent> ent)
    {
        if (!TryComp<F14MailDropComponent>(ent, out var drop))
            return;

        drop.Waiting.RemoveAll(mail => !TryComp<DeliveryComponent>(mail, out var delivery) || delivery.IsOpened);

        if (_station.GetOwningStation(ent) is { } station && GetF14Recipients(station, drop).Count > 0)
        {
            var coords = Transform(ent).Coordinates;
            _f14MailDrop = drop;

            for (var i = 0; i < ent.Comp.ContainedDeliveryAmount && drop.Waiting.Count < drop.MaxWaiting; i++)
            {
                foreach (var id in _entityTable.GetSpawns(ent.Comp.Table))
                {
                    drop.Waiting.Add(Spawn(id, coords));
                }
            }

            _f14MailDrop = null;
        }

        ent.Comp.ContainedDeliveryAmount = 0;
        UpdateDeliverySpawnerVisuals(ent, 0);
        Dirty(ent);
    }

    private bool TryPickRecipient(EntityUid station, EntityUid parcel, [NotNullWhen(true)] out GeneralStationRecord? entry)
    {
        if (_f14MailDrop is not { } drop)
            return _records.TryGetRandomRecord(station, out entry, seedEntity: parcel);

        var recipients = GetF14Recipients(station, drop);
        entry = recipients.Count > 0 ? _random.Pick(recipients) : null;
        return entry != null;
    }

    private List<GeneralStationRecord> GetF14Recipients(EntityUid station, F14MailDropComponent drop)
    {
        var recipients = new List<GeneralStationRecord>();
        foreach (var (_, record) in _records.GetRecordsOfType<GeneralStationRecord>(station))
        {
            var wanted = drop.Departments.Count == 0;
            foreach (var department in drop.Departments)
            {
                wanted |= ProtoMan.Index(department).Roles.Contains(record.JobPrototype);
            }

            foreach (var department in drop.ExcludedDepartments)
            {
                wanted &= !ProtoMan.Index(department).Roles.Contains(record.JobPrototype);
            }

            if (wanted)
                recipients.Add(record);
        }

        return recipients;
    }
}
