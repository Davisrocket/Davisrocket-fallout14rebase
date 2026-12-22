using Content.Shared.Damage.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Chat;
using Content.Server.Actions;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.Ghost;
using Content.Server._ft14.DiscordLink;
using Content.Server.Mind;
using Content.Server.Popups;
using Content.Server._ft14.TribalHunt;
using Content.Shared._ft14.TreeOfLife;
using Content.Shared._ft14.Warcry;
using Content.Shared.Administration;
using Content.Shared.Damage;
using Content.Shared.Ghost;
using Content.Shared.Database;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ft14.TreeOfLife;

/// <summary>
///     #Cythisiax Added - lets an admin, or the tribe's faction rep, become the mapped Tree of Life and use its
///     spirit powers. Reps are known from their Discord roles through Codsworth, so nobody sets anything up by hand.
///     They leave with the Leave the Tree power, which puts them back in their old body or makes them a ghost.
/// </summary>
public sealed partial class TreeOfLifeSpiritSystem : EntitySystem
{
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DiscordRoleSyncManager _roleSync = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TreeOfLifeRitesSystem _rites = default!;
    [Dependency] private TribalHuntSystem _hunt = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TreeOfLifeSpiritComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, EntitySpokeEvent>(OnSpoke);

        SubscribeLocalEvent<TreeOfLifeSpiritComponent, TreeOfLifeCommuneActionEvent>(OnCommune);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, TreeOfLifeBlessActionEvent>(OnBless);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, TreeOfLifeEntangleActionEvent>(OnEntangle);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, TreeOfLifeBloomActionEvent>(OnBloom);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, TreeOfLifeCallBeastActionEvent>(OnCallBeast);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, TreeOfLifeDemandOfferingActionEvent>(OnDemandOffering);
        SubscribeLocalEvent<TreeOfLifeSpiritComponent, TreeOfLifeLeaveActionEvent>(OnLeave);
    }

    #region Taking over the tree

    // #Cythisiax Changed - admins and the tribe's Discord rep see this, only while nobody is already the tree.
    // It's a plain right click option now, so a rep can use it from their character or as a ghost
    private void OnGetVerbs(Entity<TreeOfLifeSpiritComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!TryComp<ActorComponent>(args.User, out var actor)
            || !CanBecomeTree(ent, actor.PlayerSession)
            || IsTaken(ent))
            return;

        var session = actor.PlayerSession;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("tree-of-life-spirit-verb"),
            Act = () => Possess(ent, session),
            Impact = LogImpact.High,
        });
    }

    // #Cythisiax Added - admins, or a rep whose Discord rep role covers the tree's department
    private bool CanBecomeTree(Entity<TreeOfLifeSpiritComponent> ent, ICommonSession session)
    {
        return _admin.HasAdminFlag(session, AdminFlags.Admin)
            || _roleSync.IsRepFor(session.UserId, ent.Comp.RepDepartment);
    }

    // #Cythisiax Added - someone is in the tree, even if they've stepped out as an aghost for a moment
    private bool IsTaken(EntityUid tree)
    {
        return HasComp<ActorComponent>(tree) || _mind.TryGetMind(tree, out _, out _);
    }

    private void Possess(Entity<TreeOfLifeSpiritComponent> ent, ICommonSession session)
    {
        // #Cythisiax Changed - checked again here, the menu could be stale by the time they click
        if (!CanBecomeTree(ent, session) || IsTaken(ent))
            return;

        var (mindId, mind) = _mind.GetOrCreateMind(session.UserId);

        // #Cythisiax Added - remember their old body so leaving puts them back. A ghost gets deleted when they
        // move out of it, so there's nothing to go back to there
        ent.Comp.PreviousBody = HasComp<GhostComponent>(mind.OwnedEntity) ? null : mind.OwnedEntity;

        // a tree can talk and look around, but it can't walk off
        _mind.MakeSentient(ent.Owner, allowMovement: false, allowSpeech: true);
        _mind.TransferTo(mindId, ent.Owner, ghostCheckOverride: true, mind: mind);

        _adminLog.Add(LogType.Mind, LogImpact.High, $"{session.Name} became the Tree of Life {ToPrettyString(ent):tree}");
    }

    // #Cythisiax Added - steps out of the tree. Back into their old body if it's still there and empty, otherwise a ghost
    private void OnLeave(Entity<TreeOfLifeSpiritComponent> ent, ref TreeOfLifeLeaveActionEvent args)
    {
        if (args.Handled || !_mind.TryGetMind(ent, out var mindId, out var mind))
            return;

        args.Handled = true;
        var body = ent.Comp.PreviousBody;
        ent.Comp.PreviousBody = null;

        if (body is { } old && !TerminatingOrDeleted(old) && !_mind.TryGetMind(old, out _, out _))
        {
            _mind.TransferTo(mindId, old, mind: mind);
            _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(old):player} left the Tree of Life {ToPrettyString(ent):tree}");
            return;
        }

        _ghost.OnGhostAttempt(mindId, canReturnGlobal: false, mind: mind);
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"Someone left the Tree of Life {ToPrettyString(ent):tree} as a ghost");
    }

    private void OnMindAdded(Entity<TreeOfLifeSpiritComponent> ent, ref MindAddedMessage args)
    {
        foreach (var proto in ent.Comp.Actions)
        {
            EntityUid? action = null;
            if (_actions.AddAction(ent.Owner, ref action, proto.Id) && action != null)
                ent.Comp.ActionEntities.Add(action.Value);
        }

        _rites.TellTribe(ent, Loc.GetString("tree-of-life-spirit-awakens"));
    }

    private void OnMindRemoved(Entity<TreeOfLifeSpiritComponent> ent, ref MindRemovedMessage args)
    {
        foreach (var action in ent.Comp.ActionEntities)
        {
            _actions.RemoveAction(ent.Owner, action);
        }

        ent.Comp.ActionEntities.Clear();
        ent.Comp.PreviousBody = null; // #Cythisiax Added - forget their old body once they're out
        _rites.TellTribe(ent, Loc.GetString("tree-of-life-spirit-sleeps"));
    }

    // Whatever the tree says out loud, the whole tribe hears it
    private void OnSpoke(Entity<TreeOfLifeSpiritComponent> ent, ref EntitySpokeEvent args)
    {
        if (args.Source != ent.Owner || !HasComp<ActorComponent>(ent))
            return;

        _rites.TellTribe(ent, Loc.GetString("tree-of-life-spirit-speaks",
            ("message", FormattedMessage.EscapeText(args.Message))));
    }

    #endregion

    #region Powers

    private void OnCommune(Entity<TreeOfLifeSpiritComponent> ent, ref TreeOfLifeCommuneActionEvent args)
    {
        if (args.Handled || !TryComp<TreeOfLifeRitesComponent>(ent, out var rites))
            return;

        args.Handled = true;
        _rites.OpenUi((ent.Owner, rites), ent.Owner);
    }

    private void OnBless(Entity<TreeOfLifeSpiritComponent> ent, ref TreeOfLifeBlessActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(args.Target))
            return;

        args.Handled = true;
        var target = args.Target;

        if (HasComp<DamageableComponent>(target))
            _damageable.TryChangeDamage(target, ent.Comp.BlessHealing, true, origin: ent);

        if (HasComp<MovementSpeedModifierComponent>(target))
        {
            var buff = EnsureComp<WarcryBuffComponent>(target);
            buff.SpeedBonus = Math.Max(buff.SpeedBonus, ent.Comp.BlessSpeedBonus);
            var expires = _timing.CurTime + ent.Comp.BlessSpeedDuration;
            if (expires > buff.ExpiresAt)
                buff.ExpiresAt = expires;

            Dirty(target, buff);
            _movementSpeed.RefreshMovementSpeedModifiers(target);
        }

        _popup.PopupEntity(Loc.GetString("tree-of-life-spirit-blessed"), target, target);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"Tree of Life {ToPrettyString(ent):tree} blessed {ToPrettyString(target):target}");
    }

    private void OnEntangle(Entity<TreeOfLifeSpiritComponent> ent, ref TreeOfLifeEntangleActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var target = args.Target;
        _movementMod.TryAddMovementSpeedModDuration(target, MovementModStatusSystem.TaserSlowdown, ent.Comp.EntangleDuration, ent.Comp.EntangleSpeed, ent.Comp.EntangleSpeed);
        _popup.PopupEntity(Loc.GetString("tree-of-life-spirit-entangled"), target, target);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"Tree of Life {ToPrettyString(ent):tree} entangled {ToPrettyString(target):target}");
    }

    private void OnBloom(Entity<TreeOfLifeSpiritComponent> ent, ref TreeOfLifeBloomActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var coords = Transform(ent).Coordinates;
        for (var i = 0; i < ent.Comp.BloomCount; i++)
        {
            Spawn(ent.Comp.BloomItem, coords);
        }

        _popup.PopupCoordinates(Loc.GetString("tree-of-life-spirit-bloom"), coords);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"Tree of Life {ToPrettyString(ent):tree} grew healing roots");
    }

    private void OnCallBeast(Entity<TreeOfLifeSpiritComponent> ent, ref TreeOfLifeCallBeastActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (!_hunt.TryCallHuntFromTree(ent))
        {
            _popup.PopupEntity(Loc.GetString("tree-of-life-spirit-hunt-busy"), ent, ent);
            return;
        }

        _adminLog.Add(LogType.Action, LogImpact.Medium, $"Tree of Life {ToPrettyString(ent):tree} called a hunt");
    }

    private void OnDemandOffering(Entity<TreeOfLifeSpiritComponent> ent, ref TreeOfLifeDemandOfferingActionEvent args)
    {
        if (args.Handled || !TryComp<TreeOfLifeRitesComponent>(ent, out var rites))
            return;

        args.Handled = true;
        if (!_rites.TryStartOffering((ent.Owner, rites), force: true))
            _popup.PopupEntity(Loc.GetString("tree-of-life-spirit-offering-busy"), ent, ent);
    }

    #endregion
}
