using Content.Shared.Botany.Systems;
using System.Linq; // #Cythisiax Added
using Content.Server.Chat.Managers; // #Cythisiax Added
using Content.Server.Popups; // #Cythisiax Added
using Content.Server._ft14.TribalHunt; // #Cythisiax Added - hunts feed the tree
using Content.Server._ft14.SmokeSignal; // #Cythisiax Added
using Content.Shared._ft14.SmokeSignal; // #Cythisiax Added
using Content.Shared._ft14.TreeOfLife;
using Content.Shared.Botany.Components; // #Cythisiax Added
using Content.Shared.Chat; // #Cythisiax Added
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Roles.Jobs;
using Content.Shared.Stacks; // #Cythisiax Added
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Player; // #Cythisiax Added
using Robust.Shared.Prototypes; // #Cythisiax Added
using Robust.Shared.Random; // #Cythisiax Added
using Robust.Shared.Timing;
using Robust.Shared.Utility; // #Cythisiax Added

namespace Content.Server._ft14.TreeOfLife;

public sealed partial class TreeOfLifeRitesSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PlantTraySystem _plantTray = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    // #Cythisiax Added - for Green Hand, offerings and laws
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SmokeSignalSystem _signals = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<TreeOfLifeRitesComponent, GetVerbsEvent<ActivationVerb>>(OnGetVerb);
        SubscribeLocalEvent<TreeOfLifeRitesComponent, TreeOfLifeSelectRiteMessage>(OnSelectRite);
        // #Cythisiax Added - offerings and laws
        SubscribeLocalEvent<TreeOfLifeRitesComponent, TreeOfLifeAskOfferingMessage>(OnAskOffering);
        SubscribeLocalEvent<TreeOfLifeRitesComponent, TreeOfLifeAddLawMessage>(OnAddLaw);
        SubscribeLocalEvent<TreeOfLifeRitesComponent, TreeOfLifeRemoveLawMessage>(OnRemoveLaw);
        SubscribeLocalEvent<TreeOfLifeOfferingsComponent, InteractUsingEvent>(OnInteractUsing);
        // #Cythisiax Added - a won hunt pleases the tree
        SubscribeLocalEvent<TribalHuntCompletedEvent>(OnHuntCompleted);
    }

    // #Cythisiax Added - favour goes up on a won hunt, a legendary also opens a law slot
    private void OnHuntCompleted(TribalHuntCompletedEvent args)
    {
        var query = EntityQueryEnumerator<TreeOfLifeRitesComponent>();
        while (query.MoveNext(out var uid, out var rites))
        {
            var gain = args.Legendary ? rites.LegendaryFavourGain : rites.HuntFavourGain;
            var before = rites.HuntFavour;
            rites.HuntFavour = Math.Min(rites.MaxHuntFavour, rites.HuntFavour + gain);

            if (rites.HuntFavour > before)
                TellTribe(uid, Loc.GetString("tree-of-life-hunt-favour-grew", ("favour", FavourText(rites.HuntFavour))));

            if (args.Legendary && rites.BonusLawSlots < rites.MaxBonusLawSlots)
            {
                rites.BonusLawSlots++;
                TellTribe(uid, Loc.GetString("tree-of-life-hunt-law-slot"));
            }
        }
    }

    // #Cythisiax Added - favour shown as a whole number for the tribe
    private static int FavourText(float favour)
    {
        return (int) Math.Round(favour);
    }

    // #Cythisiax Added - Green Hand pulses and offerings running out of time
    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<TreeOfLifeRitesComponent>();
        while (query.MoveNext(out var uid, out var rites))
        {
            // #Cythisiax Added - favour slowly fades
            if (rites.HuntFavour > 0f)
                rites.HuntFavour = Math.Max(0f, rites.HuntFavour - rites.HuntFavourFadePerMinute * frameTime / 60f);

            if (rites.ActiveRite == TreeOfLifeRite.GreenHand && now >= rites.NextGreenHandPulse)
            {
                rites.NextGreenHandPulse = now + rites.GreenHandPulse;
                PulseGreenHand(uid, rites);
            }

            if (TryComp<TreeOfLifeOfferingsComponent>(uid, out var offerings)
                && offerings.ActiveRequest >= 0
                && now >= offerings.ExpiresAt)
            {
                offerings.ActiveRequest = -1;
                offerings.Given = 0;
                offerings.NextRequestAt = now + offerings.Cooldown;
                TellTribe(uid, Loc.GetString("tree-of-life-offering-expired"));
            }
        }
    }

    private void OnGetVerb(Entity<TreeOfLifeRitesComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString("tree-of-life-rites-verb"),
            Act = () => OpenUi(ent, user),
            Priority = 2,
        });
    }

    // #Cythisiax Changed - public so the tree spirit can open its own window
    public void OpenUi(Entity<TreeOfLifeRitesComponent> ent, EntityUid user)
    {
        _ui.OpenUi(ent.Owner, TreeOfLifeRitesUiKey.Key, user);
        _ui.SetUiState(ent.Owner, TreeOfLifeRitesUiKey.Key, BuildState(ent, user));
    }

    private void OnSelectRite(Entity<TreeOfLifeRitesComponent> ent, ref TreeOfLifeSelectRiteMessage args)
    {
        if (args.Actor is not { Valid: true } user
            || !CanUse(user, ent)
            || !IsShaman(user, ent))
            return;

        // #Cythisiax Changed - the tree spirit itself doesn't have to wait out the cooldown
        if (user != ent.Owner && ent.Comp.NextChangeAt is { } next && _timing.CurTime < next)
            return;

        // #Cythisiax Changed - Green Hand works now, only None is off limits
        if (args.Rite is TreeOfLifeRite.None)
            return;

        ent.Comp.ActiveRite = args.Rite;
        ent.Comp.NextChangeAt = _timing.CurTime + ent.Comp.ChangeCooldown;
        ent.Comp.NextGreenHandPulse = _timing.CurTime;
        Dirty(ent);
        TellTribe(ent.Owner, Loc.GetString("tree-of-life-rite-chosen", ("rite", Loc.GetString(RiteName(args.Rite)))));
        RefreshUi(ent);
    }

    // #Cythisiax Added - the tree spirit counts as standing right next to itself
    private bool CanUse(EntityUid user, Entity<TreeOfLifeRitesComponent> ent)
    {
        return user == ent.Owner || _interaction.InRangeUnobstructed(user, ent.Owner);
    }

    // #Cythisiax Added - pushes fresh info to everyone who has the window open
    private void RefreshUi(Entity<TreeOfLifeRitesComponent> ent)
    {
        foreach (var actor in _ui.GetActors(ent.Owner, TreeOfLifeRitesUiKey.Key).ToList())
        {
            _ui.SetUiState(ent.Owner, TreeOfLifeRitesUiKey.Key, BuildState(ent, actor));
        }
    }

    private TreeOfLifeRitesState BuildState(Entity<TreeOfLifeRitesComponent> ent, EntityUid user)
    {
        var now = _timing.CurTime;
        var seconds = ent.Comp.NextChangeAt is { } next && user != ent.Owner
            ? Math.Max(0, (int) Math.Ceiling((next - now).TotalSeconds))
            : 0;

        // #Cythisiax Added - offering and law info
        var offeringText = Loc.GetString("tree-of-life-offering-none");
        var given = 0;
        var needed = 0;
        var offeringWait = 0;
        var canAsk = false;
        if (TryComp<TreeOfLifeOfferingsComponent>(ent, out var offerings))
        {
            if (offerings.ActiveRequest >= 0 && offerings.ActiveRequest < offerings.Requests.Count)
            {
                var request = offerings.Requests[offerings.ActiveRequest];
                offeringText = Loc.GetString("tree-of-life-offering-wants",
                    ("wants", Loc.GetString(request.Name)),
                    ("minutes", Math.Max(0, (int) Math.Ceiling((offerings.ExpiresAt - now).TotalMinutes))));
                given = offerings.Given;
                needed = request.Count;
            }
            else
            {
                offeringWait = Math.Max(0, (int) Math.Ceiling((offerings.NextRequestAt - now).TotalSeconds));
                canAsk = IsShaman(user, ent) && offerings.Requests.Count > 0 && offeringWait == 0;
            }
        }

        return new TreeOfLifeRitesState(
            ent.Comp.ActiveRite,
            seconds,
            IsShaman(user, ent) && seconds == 0,
            offeringText,
            given,
            needed,
            offeringWait,
            canAsk,
            new List<string>(ent.Comp.Laws),
            CanWriteLaws(user, ent))
        {
            // #Cythisiax Added - hunt favour shows in the window too
            HuntFavour = (int) Math.Ceiling(ent.Comp.HuntFavour),
            MaxHuntFavour = (int) ent.Comp.MaxHuntFavour,
        };
    }

    // #Cythisiax Changed - takes the tree too so the tree spirit always counts as a Shaman
    private bool IsShaman(EntityUid user, Entity<TreeOfLifeRitesComponent> ent)
    {
        return user == ent.Owner || HasJob(user, ent.Comp.ShamanJobs);
    }

    // #Cythisiax Added - only Great Shamans (and the tree spirit) carve laws
    private bool CanWriteLaws(EntityUid user, Entity<TreeOfLifeRitesComponent> ent)
    {
        return user == ent.Owner || HasJob(user, ent.Comp.LawWriterJobs);
    }

    private bool HasJob(EntityUid user, HashSet<string> jobs)
    {
        return _mind.TryGetMind(user, out var mind, out _)
            && _jobs.MindTryGetJob(mind, out var job)
            && jobs.Contains(job.ID);
    }

    // #Cythisiax Added - rite names for messages
    private static string RiteName(TreeOfLifeRite rite)
    {
        return rite switch
        {
            TreeOfLifeRite.Returning => "tree-of-life-rite-returning",
            TreeOfLifeRite.Hearth => "tree-of-life-rite-hearth",
            TreeOfLifeRite.GreenHand => "tree-of-life-rite-green-hand",
            _ => "tree-of-life-rite-none",
        };
    }

    #region Green Hand

    // #Cythisiax Added - every pulse, crops near the tree skip part of their growth wait and lose some weeds and pests
    private void PulseGreenHand(EntityUid tree, TreeOfLifeRitesComponent rites)
    {
        var coords = Transform(tree).Coordinates;
        // #Cythisiax Changed - hunt favour makes the skip bigger, but never past the cap
        var skip = Math.Min(rites.GreenHandMaxSkip, rites.GreenHandCycleSkip + rites.HuntFavour * rites.GreenHandSkipPerFavour);
        foreach (var tray in _lookup.GetEntitiesInRange<PlantTrayComponent>(coords, rites.GreenHandRange))
        {
            // weeds and pests live on the tray, the growth cycle lives on the plant growing in it
            if (tray.Comp.PlantEntity is not { } plant || !TryComp<PlantHolderComponent>(plant, out var holder) || holder.Dead)
                continue;

            holder.LastCycle -= TimeSpan.FromTicks((long) (holder.CycleDelay.Ticks * skip));
            // the tray is write-restricted to Wizden's PlantTraySystem, which clamps the levels
            _plantTray.AdjustWeed(tray.AsNullable(), -0.5f);
            _plantTray.AdjustPest(tray.AsNullable(), -0.5f);
        }
    }

    #endregion

    #region Laws

    // #Cythisiax Added - a Great Shaman carves a law, the whole tribe hears about it
    private void OnAddLaw(Entity<TreeOfLifeRitesComponent> ent, ref TreeOfLifeAddLawMessage args)
    {
        if (args.Actor is not { Valid: true } user
            || !CanUse(user, ent)
            || !CanWriteLaws(user, ent))
            return;

        var text = args.Text.Trim();
        if (text.Length == 0 || ent.Comp.Laws.Count >= ent.Comp.MaxLaws + ent.Comp.BonusLawSlots) // #Cythisiax Changed - legendary kills open extra slots
            return;

        if (text.Length > ent.Comp.MaxLawLength)
            text = text[..ent.Comp.MaxLawLength];

        ent.Comp.Laws.Add(text);
        TellTribe(ent.Owner, Loc.GetString("tree-of-life-law-added",
            ("writer", Name(user)), ("number", ent.Comp.Laws.Count), ("law", FormattedMessage.EscapeText(text))));
        RefreshUi(ent);
    }

    private void OnRemoveLaw(Entity<TreeOfLifeRitesComponent> ent, ref TreeOfLifeRemoveLawMessage args)
    {
        if (args.Actor is not { Valid: true } user
            || !CanUse(user, ent)
            || !CanWriteLaws(user, ent)
            || args.Index < 0
            || args.Index >= ent.Comp.Laws.Count)
            return;

        var law = ent.Comp.Laws[args.Index];
        ent.Comp.Laws.RemoveAt(args.Index);
        TellTribe(ent.Owner, Loc.GetString("tree-of-life-law-removed", ("writer", Name(user)), ("law", FormattedMessage.EscapeText(law))));
        RefreshUi(ent);
    }

    #endregion

    #region Offerings

    // #Cythisiax Added - a Shaman asks, the tree picks one request at random
    private void OnAskOffering(Entity<TreeOfLifeRitesComponent> ent, ref TreeOfLifeAskOfferingMessage args)
    {
        if (args.Actor is not { Valid: true } user
            || !CanUse(user, ent)
            || !IsShaman(user, ent))
            return;

        TryStartOffering(ent, force: false);
    }

    // #Cythisiax Added - force skips the rest timer, the tree spirit uses that
    public bool TryStartOffering(Entity<TreeOfLifeRitesComponent> ent, bool force)
    {
        if (!TryComp<TreeOfLifeOfferingsComponent>(ent, out var offerings)
            || offerings.Requests.Count == 0
            || offerings.ActiveRequest >= 0)
            return false;

        var now = _timing.CurTime;
        if (!force && now < offerings.NextRequestAt)
            return false;

        offerings.ActiveRequest = _random.Next(offerings.Requests.Count);
        offerings.Given = 0;
        offerings.ExpiresAt = now + offerings.TimeLimit;

        var request = offerings.Requests[offerings.ActiveRequest];
        TellTribe(ent.Owner, Loc.GetString("tree-of-life-offering-asked",
            ("count", request.Count), ("wants", Loc.GetString(request.Name)),
            ("minutes", (int) offerings.TimeLimit.TotalMinutes)));
        RefreshUi(ent);
        return true;
    }

    // #Cythisiax Added - using a wanted item on the tree hands it over
    private void OnInteractUsing(Entity<TreeOfLifeOfferingsComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.ActiveRequest < 0 || ent.Comp.ActiveRequest >= ent.Comp.Requests.Count)
            return;

        var request = ent.Comp.Requests[ent.Comp.ActiveRequest];
        if (!Matches(args.Used, request))
            return;

        args.Handled = true;
        var missing = request.Count - ent.Comp.Given;
        int taken;
        if (TryComp<StackComponent>(args.Used, out var stack))
        {
            taken = Math.Min(missing, stack.Count);
            _stack.TryUse((args.Used, stack), taken);
        }
        else
        {
            taken = 1;
            QueueDel(args.Used);
        }

        ent.Comp.Given += taken;
        _popup.PopupEntity(Loc.GetString("tree-of-life-offering-taken",
            ("given", ent.Comp.Given), ("count", request.Count)), ent.Owner, args.User);

        if (ent.Comp.Given >= request.Count)
            FinishOffering(ent, request);

        if (TryComp<TreeOfLifeRitesComponent>(ent, out var rites))
            RefreshUi((ent.Owner, rites));
    }

    private void FinishOffering(Entity<TreeOfLifeOfferingsComponent> ent, TreeOfLifeOfferingRequest request)
    {
        var coords = Transform(ent).Coordinates;
        foreach (var reward in request.Rewards)
        {
            if (_proto.HasIndex<EntityPrototype>(reward))
                Spawn(reward, coords);
        }

        ent.Comp.ActiveRequest = -1;
        ent.Comp.Given = 0;
        ent.Comp.NextRequestAt = _timing.CurTime + ent.Comp.Cooldown;
        TellTribe(ent.Owner, Loc.GetString("tree-of-life-offering-done"));
    }

    // Counts the item's own id, any of its parents, or its stack type
    private bool Matches(EntityUid used, TreeOfLifeOfferingRequest request)
    {
        if (TryComp<StackComponent>(used, out var stack) && request.Accepts.Contains(stack.StackTypeId))
            return true;

        if (MetaData(used).EntityPrototype is not { } proto)
            return false;

        if (request.Accepts.Contains(proto.ID))
            return true;

        var parents = _proto.EnumerateParents<EntityPrototype>(proto.ID);
        if (parents == null)
            return false;

        foreach (var parent in parents)
        {
            if (request.Accepts.Contains(parent.ID))
                return true;
        }

        return false;
    }

    #endregion

    // #Cythisiax Added - a private message to every living tribe member, uses the tree's tribe signal to find them
    public void TellTribe(EntityUid tree, string message)
    {
        if (!TryComp<SmokeSignalComponent>(tree, out var signal))
            return;

        foreach (var member in _signals.GetRecipients(signal))
        {
            if (TryComp<ActorComponent>(member, out var actor))
                _chat.ChatMessageToOne(ChatChannel.Emotes, message, message, EntityUid.Invalid, false, actor.PlayerSession.Channel);
        }

        // the tree spirit hears its own tribe news too
        if (TryComp<ActorComponent>(tree, out var treeActor))
            _chat.ChatMessageToOne(ChatChannel.Emotes, message, message, EntityUid.Invalid, false, treeActor.PlayerSession.Channel);
    }
}
