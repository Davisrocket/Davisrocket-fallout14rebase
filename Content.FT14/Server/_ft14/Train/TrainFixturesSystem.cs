// #Cythisiax Added - Runs the horn cord, schedule board, ticket machine, fare doors and conductor console on the train.
using Content.Server.Popups;
using Content.Shared.Access.Systems;
using Content.Shared.Doors;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Roles.Jobs;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.UserInterface;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Train;

/// <summary>
/// Everything on the train people can poke at.
/// The horn cord blows the horn. The schedule board says where the train is going and when.
/// The ticket machine sells a ticket for caps. The fare doors let people on with a ticket, or take the fare
/// straight out of their hand or wallet. The conductor console opens the train panel for the conductor.
/// </summary>
public sealed partial class TrainFixturesSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TrainSystem _train = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedJobSystem _jobs = default!;

    private static readonly TimeSpan WarnEvery = TimeSpan.FromSeconds(3);
    private static readonly string[] Pockets = { "pocket1", "pocket2" };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TrainHornCordComponent, ActivateInWorldEvent>(OnHornPulled);
        SubscribeLocalEvent<TrainScheduleBoardComponent, ExaminedEvent>(OnBoardExamined);
        SubscribeLocalEvent<TrainTicketMachineComponent, InteractUsingEvent>(OnMachineUsed);
        SubscribeLocalEvent<TrainTicketMachineComponent, ExaminedEvent>(OnMachineExamined);
        SubscribeLocalEvent<TrainTicketComponent, ExaminedEvent>(OnTicketExamined);
        SubscribeLocalEvent<TrainFareDoorComponent, BeforeDoorOpenedEvent>(OnFareDoorOpening);
        SubscribeLocalEvent<TrainFareDoorComponent, ExaminedEvent>(OnFareDoorExamined);
        SubscribeLocalEvent<TrainConsoleComponent, ActivatableUIOpenAttemptEvent>(OnConsoleOpenAttempt);
    }

    #region Horn

    private void OnHornPulled(Entity<TrainHornCordComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var now = _timing.CurTime;
        if (now < ent.Comp.NextPull)
        {
            _popup.PopupEntity(Loc.GetString("train-horn-wait"), ent, args.User);
            return;
        }

        ent.Comp.NextPull = now + ent.Comp.Cooldown;

        // Off the train the cord still makes a noise, it just isn't hooked up to anything big.
        var target = _train.TrainUnder(ent)?.Owner ?? ent.Owner;
        _train.SoundHorn(target);
        _popup.PopupEntity(Loc.GetString("train-horn-pulled"), ent, args.User);
    }

    #endregion

    #region Schedule board

    private void OnBoardExamined(Entity<TrainScheduleBoardComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if ((_train.TrainUnder(ent) ?? _train.AnyTrain()) is not { } train)
        {
            args.PushMarkup(Loc.GetString("train-board-no-train"));
            return;
        }

        var (_, _, status) = _train.Describe(train.Comp);
        args.PushMarkup(Loc.GetString("train-board-status", ("status", status)));
    }

    #endregion

    #region Tickets and fares

    private void OnMachineExamined(Entity<TrainTicketMachineComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("train-ticket-machine-price", ("price", ent.Comp.Price)));
    }

    private void OnTicketExamined(Entity<TrainTicketComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(TicketStillGood(ent.Comp) ? "train-ticket-good" : "train-ticket-used"));
    }

    private void OnMachineUsed(Entity<TrainTicketMachineComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<StackComponent>(args.Used, out var stack) || stack.StackTypeId != ent.Comp.Currency)
            return;

        args.Handled = true;
        if (!_stack.TryUse((args.Used, stack), ent.Comp.Price)) // #Cythisiax Fixed - Wizden stack API is TryUse(Entity, amount)
        {
            _popup.PopupEntity(Loc.GetString("train-ticket-machine-short", ("price", ent.Comp.Price)), ent, args.User);
            return;
        }

        var ticket = Spawn(ent.Comp.Ticket, Transform(ent).Coordinates);
        _hands.PickupOrDrop(args.User, ticket);
        if (ent.Comp.SellSound != null)
            _audio.PlayPvs(ent.Comp.SellSound, ent);
        _popup.PopupEntity(Loc.GetString("train-ticket-machine-sold"), ent, args.User);
    }

    private void OnFareDoorExamined(Entity<TrainFareDoorComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("train-fare-door-examine", ("fare", ent.Comp.Fare)));
    }

    private void OnFareDoorOpening(Entity<TrainFareDoorComponent> ent, ref BeforeDoorOpenedEvent args)
    {
        if (args.Cancelled)
            return;

        // Nobody behind it, or a pushed crate or thrown thing bumping it. That's not getting anyone on for free.
        if (args.User is not { } user || !HasComp<MobStateComponent>(user))
        {
            args.Cancel();
            return;
        }

        // Only players pay. Wasteland critters and NPCs aren't stopped by it.
        if (!HasComp<ActorComponent>(user))
            return;

        // Standing on the train already, so they're getting off or moving about. Always free.
        var doorGrid = Transform(ent).GridUid;
        if (doorGrid == null || Transform(user).GridUid == doorGrid)
            return;

        if (IsConductor(user, ent.Comp.FreeAccess, ent.Comp.FreeJob))
            return;

        Entity<TrainComponent>? train = null;
        if (TryComp<TrainComponent>(doorGrid, out var trainComp))
            train = (doorGrid.Value, trainComp);

        // A ticket they already have does the job, punching it if it's fresh.
        if (FindGoodTicket(user, train) is { } ticket)
        {
            Punch(ticket, train);
            return;
        }

        // No ticket. Take the fare from caps in their hands or wallet and give them a punched ticket for it.
        if (TryTakeCaps(user, ent.Comp.Currency, ent.Comp.Fare))
        {
            var bought = Spawn(ent.Comp.Ticket, Transform(user).Coordinates);
            if (TryComp<TrainTicketComponent>(bought, out var boughtComp))
                Punch((bought, boughtComp), train);
            _hands.PickupOrDrop(user, bought);
            _popup.PopupEntity(Loc.GetString("train-fare-paid", ("fare", ent.Comp.Fare)), ent, user);
            return;
        }

        args.Cancel();

        var now = _timing.CurTime;
        if (ent.Comp.LastWarned.TryGetValue(user, out var last) && now - last < WarnEvery)
            return;

        if (ent.Comp.LastWarned.Count > 64) // don't let the list grow all round
            ent.Comp.LastWarned.Clear();
        ent.Comp.LastWarned[user] = now;
        _popup.PopupEntity(Loc.GetString("train-fare-needed", ("fare", ent.Comp.Fare)), ent, user);
    }

    /// <summary>
    /// A ticket on this person that still works for the train's current leg.
    /// </summary>
    private Entity<TrainTicketComponent>? FindGoodTicket(EntityUid user, Entity<TrainComponent>? train)
    {
        foreach (var item in CarriedThings(user))
        {
            if (TryComp<TrainTicketComponent>(item, out var ticket) && TicketGoodFor(ticket, train))
                return (item, ticket);
        }

        return null;
    }

    private static bool TicketGoodFor(TrainTicketComponent ticket, Entity<TrainComponent>? train)
    {
        if (ticket.PunchedTrip == null)
            return true;

        return train is { } t && ticket.PunchedTrain == t.Owner && ticket.PunchedTrip == t.Comp.TripNumber;
    }

    /// <summary>
    /// For examining, whether the ticket is unused or still good for the train it was punched on.
    /// </summary>
    private bool TicketStillGood(TrainTicketComponent ticket)
    {
        if (ticket.PunchedTrip == null)
            return true;

        if (ticket.PunchedTrain is not { } trainUid || !TryComp<TrainComponent>(trainUid, out var train))
            return false;

        return ticket.PunchedTrip == train.TripNumber;
    }

    private static void Punch(Entity<TrainTicketComponent> ticket, Entity<TrainComponent>? train)
    {
        if (ticket.Comp.PunchedTrip != null || train is not { } t)
            return;

        ticket.Comp.PunchedTrip = t.Comp.TripNumber;
        ticket.Comp.PunchedTrain = t.Owner;
    }

    /// <summary>
    /// What someone has in their hands and pockets, and what's loose in their wallet.
    /// </summary>
    private IEnumerable<EntityUid> CarriedThings(EntityUid user)
    {
        foreach (var held in _hands.EnumerateHeld(user))
        {
            yield return held;
        }

        foreach (var pocket in Pockets)
        {
            if (_inventory.TryGetSlotEntity(user, pocket, out var inPocket))
                yield return inPocket.Value;
        }

        if (_inventory.TryGetSlotEntity(user, "wallet", out var wallet) && TryComp<StorageComponent>(wallet, out var storage))
        {
            foreach (var inside in storage.Container.ContainedEntities)
            {
                yield return inside;
            }
        }
    }

    /// <summary>
    /// Takes this many caps out of the person's hands and wallet, only if they have enough all together.
    /// </summary>
    private bool TryTakeCaps(EntityUid user, ProtoId<StackPrototype> currency, int amount)
    {
        var stacks = new List<(EntityUid Uid, StackComponent Stack)>();
        var total = 0;
        foreach (var item in CarriedThings(user))
        {
            if (!TryComp<StackComponent>(item, out var stack) || stack.StackTypeId != currency)
                continue;

            stacks.Add((item, stack));
            total += stack.Count;
        }

        if (total < amount)
            return false;

        var left = amount;
        foreach (var (uid, stack) in stacks)
        {
            if (left <= 0)
                break;

            var take = Math.Min(left, stack.Count);
            if (_stack.TryUse((uid, stack), take)) // #Cythisiax Fixed - Wizden stack API is TryUse(Entity, amount)
                left -= take;
        }

        return left <= 0;
    }

    #endregion

    #region Conductor

    /// <summary>
    /// True if this person counts as the train's conductor, by their access or by their job.
    /// </summary>
    public bool IsConductor(EntityUid user, ProtoId<Content.Shared.Access.AccessLevelPrototype> access, ProtoId<Content.Shared.Roles.JobPrototype> job)
    {
        if (_access.FindAccessTags(user).Contains(access))
            return true;

        return _mind.TryGetMind(user, out var mindId, out _) && _jobs.MindHasJobWithId(mindId, job);
    }

    private void OnConsoleOpenAttempt(Entity<TrainConsoleComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled || IsConductor(args.User, ent.Comp.Access, ent.Comp.Job))
            return;

        args.Cancel();
        _popup.PopupEntity(Loc.GetString("train-console-not-conductor"), ent, args.User);
    }

    #endregion
}
