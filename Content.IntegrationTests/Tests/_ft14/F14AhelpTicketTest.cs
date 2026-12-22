// #Cythisiax Added - ahelp tickets: a player's ahelp opens one, only an admin can claim or resolve it, and every step
// is saved to help_ticket_event.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Shared._ft14.Administration;
using ClientBwoinkSystem = Content.Client.Administration.Systems.BwoinkSystem;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14AhelpTicketTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    [Test]
    public async Task TicketIsOpenedClaimedResolvedAndSaved()
    {
        var server = Pair.Server;
        var client = Pair.Client;
        var admins = server.ResolveDependency<IAdminManager>();
        var db = server.ResolveDependency<IServerDbManager>();
        var session = ServerSession!;
        var userId = session.UserId;
        var bwoink = CEntMan.System<ClientBwoinkSystem>();

        // the message below has to come from a plain player
        await server.WaitPost(() =>
        {
            if (admins.IsAdmin(session))
                admins.DeAdmin(session);
        });
        await Pair.RunTicksSync(10);

        await client.WaitPost(() => bwoink.Send(userId, "help, I am stuck", false, false));
        await Pair.RunTicksSync(10);

        var events = await SavedEvents(db, userId.UserId, 1);
        Assert.That(events.Select(e => e.EventType), Is.EqualTo(new[] { (int) HelpTicketEventType.Created }));
        Assert.That(events[0].AdminId, Is.Null);
        var ticketId = events[0].TicketId;

        // a player cannot claim or resolve, even their own ticket
        await client.WaitPost(() =>
        {
            bwoink.ClaimTicket(ticketId);
            bwoink.ResolveTicket(ticketId);
        });
        await Pair.RunTicksSync(10);
        Assert.That(await SavedEvents(db, userId.UserId, 1), Has.Count.EqualTo(1));

        await server.WaitPost(() =>
        {
            if (admins.GetAdminData(session, includeDeAdmin: true) != null)
                admins.ReAdmin(session);
            else
                admins.PromoteHost(session);
        });
        await Pair.RunTicksSync(30);

        // a new admin is sent this round's tickets
        await client.WaitAssertion(() =>
        {
            Assert.That(bwoink.CachedTickets.ContainsKey(userId), "the admin was not sent the ticket");
            Assert.That(bwoink.CachedTickets[userId].Status, Is.EqualTo(HelpTicketStatus.Open));
        });

        await client.WaitPost(() => bwoink.ClaimTicket(ticketId));
        await Pair.RunTicksSync(10);
        await client.WaitAssertion(() =>
        {
            Assert.That(bwoink.CachedTickets[userId].Status, Is.EqualTo(HelpTicketStatus.Claimed));
            Assert.That(bwoink.CachedTickets[userId].ClaimedByName, Is.EqualTo(session.Name));
        });

        await client.WaitPost(() => bwoink.ResolveTicket(ticketId));
        await Pair.RunTicksSync(10);
        await client.WaitAssertion(() =>
        {
            Assert.That(bwoink.CachedTickets[userId].Status, Is.EqualTo(HelpTicketStatus.Resolved));
            Assert.That(bwoink.CachedTickets[userId].ResolvedByName, Is.EqualTo(session.Name));
        });

        events = await SavedEvents(db, userId.UserId, 3);
        Assert.That(events.Select(e => e.EventType), Is.EquivalentTo(new[]
        {
            (int) HelpTicketEventType.Created,
            (int) HelpTicketEventType.Claimed,
            (int) HelpTicketEventType.Resolved,
        }));
        foreach (var e in events.Where(e => e.EventType != (int) HelpTicketEventType.Created))
        {
            Assert.That(e.AdminId, Is.EqualTo(userId.UserId));
            Assert.That(e.TicketId, Is.EqualTo(ticketId));
        }
    }

    // saving is fire and forget, so give it some ticks to arrive
    private async Task<List<HelpTicketEvent>> SavedEvents(IServerDbManager db, Guid player, int expected)
    {
        var found = new List<HelpTicketEvent>();
        for (var attempt = 0; attempt < 60; attempt++)
        {
            Task<(List<HelpTicketEvent> Events, int TotalCount)> query = default!;
            await Pair.Server.WaitPost(() => query = db.GetHelpTicketEventsAsync(player));
            while (!query.IsCompleted)
            {
                await Pair.RunTicksSync(1);
            }

            found = (await query).Events;
            if (found.Count >= expected)
                break;

            await Pair.RunTicksSync(1);
        }

        return found;
    }
}
