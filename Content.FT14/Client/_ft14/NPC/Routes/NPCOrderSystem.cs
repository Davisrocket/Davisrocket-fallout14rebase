// #Cythisiax Added - as an aghost, pick AI mobs with the mouse and send them around, RTS style
using System.Numerics;
using Content.Client.Administration.Managers;
using Content.Client.Construction;
using Content.Client.ContextMenu.UI;
using Content.Shared._ft14.NPC.Routes;
using Content.Shared.Administration;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Input;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Client._ft14.NPC.Routes;

/// <summary>
/// Lets an admin order AI mobs around with the mouse.
/// It only does anything while the NPC Controller button in the sandbox panel is switched on.
///
/// Picking. Left click a mob with an empty hand to pick just that one. Ctrl left click a mob to add it or take it out.
/// Ctrl left drag draws a box and picks every mob inside it. Left click anything else to let go of them all.
///
/// Sending. Right click the ground and the picked mobs bunch up around that spot.
/// Right click and drag to line them up. The line starts where you pressed and runs the way you dragged,
/// with the mobs spread evenly along it. Hold Ctrl while doing either to add it as another stop after their current ones.
/// Right click another mob, a player or an object and they all go attack it.
/// Alt right click anything, even one of the picked mobs or your own ghost, and they all follow it around.
/// Right click one of the picked mobs to cancel all their orders.
///
/// Picked mobs stay on screen for the admin however far they walk, the server keeps sending them while they're picked.
///
/// With the controller off, or nothing picked, every click works like normal.
/// </summary>
public sealed partial class NPCOrderSystem : EntitySystem
{
    [Dependency] private IClientAdminManager _admin = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private Content.Client.Popups.PopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    // How close the mob gets before a stop drops off the drawn path, a bit looser than the server's check
    private const float ReachedRange = 2.5f;

    // A drag shorter than this counts as a plain click
    private const float DragThreshold = 0.75f;

    // Closest the mobs stand to each other in a line or a bunch
    private const float MinSpacing = 1.1f;

    // Same cap as the server so the preview matches what really happens
    private const int MaxMobs = 100;

    /// <summary>
    /// The mobs the admin has picked, in the order they were picked.
    /// </summary>
    public readonly List<EntityUid> Selected = new();

    /// <summary>
    /// Picked mobs the server has said really are AI mobs.
    /// </summary>
    public readonly HashSet<EntityUid> Confirmed = new();

    /// <summary>
    /// The stops each picked mob still has to walk, for drawing.
    /// </summary>
    public readonly Dictionary<EntityUid, List<EntityCoordinates>> Paths = new();

    /// <summary>
    /// What each picked mob was told to attack, for drawing.
    /// </summary>
    public readonly Dictionary<EntityUid, EntityUid> Attacks = new();

    /// <summary>
    /// What each picked mob was told to follow, for drawing.
    /// </summary>
    public readonly Dictionary<EntityUid, EntityUid> Follows = new();

    /// <summary>
    /// True while the right click went down with Alt held, which means follow instead of attack.
    /// </summary>
    public bool LineFollow { get; private set; }

    /// <summary>
    /// The thing under the mouse when the right click went down. A right click with no drag on it means attack it.
    /// </summary>
    public EntityUid LineClicked { get; private set; }

    /// <summary>
    /// The admin's own body, so it never counts as something to attack.
    /// </summary>
    public EntityUid Admin => _player.LocalEntity ?? EntityUid.Invalid;

    /// <summary>
    /// Where the Ctrl left drag box started, while it's being drawn.
    /// </summary>
    public MapCoordinates? BoxStart { get; private set; }

    /// <summary>
    /// Where the right click drag started, while the admin is lining mobs up.
    /// </summary>
    public MapCoordinates? LineStart { get; private set; }

    private EntityUid _boxClicked;
    private bool _lineAppend;
    private bool _swallowRightUp;
    private bool _awaitingPick;

    private readonly HashSet<Entity<MobStateComponent>> _boxBuffer = new();

    /// <summary>
    /// Whether the NPC Controller is switched on. While it's off the mouse works like normal.
    /// </summary>
    public bool Enabled { get; private set; }

    /// <summary>
    /// Fires when the controller gets switched on or off, so the sandbox button can keep up.
    /// </summary>
    public event Action<bool>? EnabledChanged;

    public override void Initialize()
    {
        base.Initialize();

        _overlays.AddOverlay(new NPCOrderOverlay(EntityManager, this, _transform));

        SubscribeNetworkEvent<NPCOrderStateEvent>(OnState);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnDetached);

        // These go in front of the normal click handlers so picked mobs take the clicks.
        // When nothing is picked they return false and the normal handlers carry on as usual.
        CommandBinds.Builder
            .BindBefore(EngineKeyFunctions.Use,
                new PointerInputCmdHandler(OnLeftClick, outsidePrediction: true),
                typeof(SharedInteractionSystem), typeof(ConstructionSystem))
            .BindBefore(ContentKeyFunctions.TryPullObject,
                new PointerStateInputCmdHandler(OnCtrlLeftDown, OnCtrlLeftUp, outsidePrediction: true),
                typeof(SharedInteractionSystem))
            .BindBefore(EngineKeyFunctions.UseSecondary,
                new PointerStateInputCmdHandler(OnRightDown, OnRightUp, outsidePrediction: true),
                typeof(EntityMenuUIController))
            .BindBefore(ContentKeyFunctions.MovePulledObject,
                new PointerStateInputCmdHandler(OnCtrlRightDown, OnRightUp, outsidePrediction: true),
                typeof(PullingSystem))
            .Register<NPCOrderSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay<NPCOrderOverlay>();
        CommandBinds.Unregister<NPCOrderSystem>();
    }

    /// <summary>
    /// Switches the controller on or off. Turning it off lets go of every picked mob.
    /// Gives back false if the player isn't allowed to use it.
    /// </summary>
    public bool SetEnabled(bool enabled)
    {
        if (enabled && !_admin.HasFlag(AdminFlags.Admin))
        {
            _popup.PopupCursor(Loc.GetString("npc-orders-no-rights"));
            enabled = false;
        }

        if (Enabled != enabled)
        {
            Enabled = enabled;
            if (!enabled)
                DeselectAll();

            _popup.PopupCursor(Loc.GetString(enabled ? "npc-orders-on" : "npc-orders-off"));
        }

        EnabledChanged?.Invoke(Enabled);
        return Enabled;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!Enabled)
            return;

        // The admin lost their rights or has no body, so switch off and drop everything
        if (!CanOrder(out _))
        {
            if (!_admin.HasFlag(AdminFlags.Admin))
                SetEnabled(false);
            else
                DeselectAll();

            return;
        }

        if (Selected.Count == 0)
            return;

        for (var i = Selected.Count - 1; i >= 0; i--)
        {
            var mob = Selected[i];

            // Let go of mobs that are gone or dead
            if (!Exists(mob) ||
                TryComp<MobStateComponent>(mob, out var state) && state.CurrentState == MobState.Dead)
            {
                Remove(mob);
                continue;
            }

            // Forget attacks and follows on things that are gone
            if (Attacks.TryGetValue(mob, out var target) && !Exists(target))
                Attacks.Remove(mob);

            if (Follows.TryGetValue(mob, out var lead) && !Exists(lead))
                Follows.Remove(mob);

            // Drop stops off the drawn path as the mob reaches them, but keep the last one since it holds there
            if (!Paths.TryGetValue(mob, out var path))
                continue;

            var mobCoords = Transform(mob).Coordinates;
            while (path.Count > 1 && _transform.InRange(mobCoords, path[0], ReachedRange))
            {
                path.RemoveAt(0);
            }
        }
    }

    #region Picking

    private bool OnLeftClick(ICommonSession? session, EntityCoordinates coords, EntityUid uid)
    {
        if (!CanOrder(out var admin))
            return false;

        // Holding something or in combat mode means the admin wants to use it on the mob, so stay out of the way
        if (!IsLiveMob(uid, admin) || _hands.GetActiveItem(admin) != null || _combat.IsInCombatMode(admin))
        {
            if (Selected.Count > 0)
                DeselectAll();

            return false;
        }

        // Clicking the only picked mob again lets go of it
        if (Selected.Count == 1 && Selected[0] == uid)
        {
            DeselectAll();
            return true;
        }

        DeselectAll();
        Pick(new List<EntityUid> { uid });
        return true;
    }

    private bool OnCtrlLeftDown(ICommonSession? session, EntityCoordinates coords, EntityUid uid)
    {
        if (!CanOrder(out var admin))
            return false;

        // Ctrl clicking an item or a body still pulls it like normal
        if (uid.IsValid() && !IsLiveMob(uid, admin))
            return false;

        BoxStart = _transform.ToMapCoordinates(coords);
        _boxClicked = uid;
        return true;
    }

    private bool OnCtrlLeftUp(ICommonSession? session, EntityCoordinates coords, EntityUid uid)
    {
        if (BoxStart is not { } start)
            return false;

        BoxStart = null;

        if (!CanOrder(out var admin))
            return true;

        var end = MouseMap();
        if (end.MapId != start.MapId)
            return true;

        // A plain Ctrl click on a mob adds it or takes it out
        if ((end.Position - start.Position).Length() < DragThreshold)
        {
            if (_boxClicked.IsValid() && IsLiveMob(_boxClicked, admin))
            {
                if (Selected.Contains(_boxClicked))
                    Remove(_boxClicked);
                else
                    Pick(new List<EntityUid> { _boxClicked });
            }

            return true;
        }

        // A drag picks every living mob in the box on top of what's already picked
        _boxBuffer.Clear();
        var box = Box2.FromTwoPoints(start.Position, end.Position);
        _lookup.GetEntitiesIntersecting(start.MapId, box, _boxBuffer);

        var added = new List<EntityUid>();
        foreach (var ent in _boxBuffer)
        {
            if (Selected.Count + added.Count >= MaxMobs)
                break;

            if (!Selected.Contains(ent.Owner) && IsLiveMob(ent.Owner, admin))
                added.Add(ent.Owner);
        }

        if (added.Count > 0)
            Pick(added);

        return true;
    }

    private void Pick(List<EntityUid> mobs)
    {
        var net = new List<NetEntity>();
        foreach (var mob in mobs)
        {
            if (Selected.Count >= MaxMobs)
                break;

            Selected.Add(mob);
            net.Add(GetNetEntity(mob));
        }

        if (net.Count == 0)
            return;

        _awaitingPick = true;
        RaiseNetworkEvent(new NPCOrderSelectRequestEvent(net));
    }

    #endregion

    #region Sending

    private bool OnRightDown(ICommonSession? session, EntityCoordinates coords, EntityUid uid)
    {
        return StartLine(coords, uid, _input.IsKeyDown(Keyboard.Key.Control), _input.IsKeyDown(Keyboard.Key.Alt));
    }

    private bool OnCtrlRightDown(ICommonSession? session, EntityCoordinates coords, EntityUid uid)
    {
        return StartLine(coords, uid, true, _input.IsKeyDown(Keyboard.Key.Alt));
    }

    private bool StartLine(EntityCoordinates coords, EntityUid clicked, bool append, bool follow)
    {
        if (Selected.Count == 0 || !CanOrder(out _))
            return false;

        // Ctrl right click can come through as two key presses at once, the second one just gets eaten
        if (LineStart != null || _swallowRightUp)
            return true;

        // Right clicking one of the picked mobs cancels all their orders, unless Alt is held to follow it
        if (!follow && Selected.Contains(clicked))
        {
            _swallowRightUp = true;
            ClearOrders();
            return true;
        }

        if (!coords.IsValid(EntityManager))
            return true;

        LineStart = _transform.ToMapCoordinates(coords);
        LineClicked = clicked;
        _lineAppend = append;
        LineFollow = follow;
        return true;
    }

    private bool OnRightUp(ICommonSession? session, EntityCoordinates coords, EntityUid uid)
    {
        if (_swallowRightUp)
        {
            _swallowRightUp = false;
            return true;
        }

        if (LineStart is not { } start)
            return Selected.Count > 0;

        LineStart = null;
        var clicked = LineClicked;
        var follow = LineFollow;
        LineClicked = EntityUid.Invalid;
        LineFollow = false;

        if (!CanOrder(out var admin))
            return true;

        var end = MouseMap();
        if (end.MapId != start.MapId)
            end = start;

        // A right click on something without dragging sends them after it, with Alt they follow it instead
        if ((end.Position - start.Position).Length() < DragThreshold)
        {
            if (follow && IsFollowable(clicked))
            {
                SendFollow(clicked);
                return true;
            }

            if (!follow && IsAttackable(clicked, admin))
            {
                SendAttack(clicked);
                return true;
            }
        }

        SendOrder(start, end, _lineAppend);
        return true;
    }

    private void SendOrder(MapCoordinates start, MapCoordinates end, bool append)
    {
        var slots = GetFormation(start, end);
        if (slots.Count == 0)
            return;

        var mobs = new List<NetEntity>();
        var targets = new List<NetCoordinates>();

        foreach (var (mob, pos) in slots)
        {
            var spot = _transform.ToCoordinates(new MapCoordinates(pos, start.MapId));
            mobs.Add(GetNetEntity(mob));
            targets.Add(GetNetCoordinates(spot));

            // Draw it straight away, the server's answer corrects it right after
            if (!Paths.TryGetValue(mob, out var path))
                Paths[mob] = path = new List<EntityCoordinates>();

            if (!append)
            {
                path.Clear();
                Attacks.Remove(mob);
            }

            // Any walk order ends a follow, the server does the same
            Follows.Remove(mob);
            path.Add(spot);
        }

        RaiseNetworkEvent(new NPCOrderMoveRequestEvent(mobs, targets, append));
    }

    private void SendAttack(EntityUid target)
    {
        var net = new List<NetEntity>();
        foreach (var mob in Selected)
        {
            if (mob == target)
                continue;

            net.Add(GetNetEntity(mob));

            // Draw it straight away, the server's answer corrects it right after
            Attacks[mob] = target;
            Follows.Remove(mob);
            Paths.Remove(mob);
        }

        if (net.Count == 0)
            return;

        RaiseNetworkEvent(new NPCOrderAttackRequestEvent(net, GetNetEntity(target)));
        _popup.PopupCursor(Loc.GetString("npc-orders-attack", ("count", net.Count)));
    }

    private void SendFollow(EntityUid target)
    {
        var net = new List<NetEntity>();
        foreach (var mob in Selected)
        {
            if (mob == target)
                continue;

            net.Add(GetNetEntity(mob));

            // Draw it straight away, the server's answer corrects it right after
            Follows[mob] = target;
            Attacks.Remove(mob);
            Paths.Remove(mob);
        }

        if (net.Count == 0)
            return;

        RaiseNetworkEvent(new NPCOrderFollowRequestEvent(net, GetNetEntity(target)));
        _popup.PopupCursor(Loc.GetString("npc-orders-follow", ("count", net.Count)));
    }

    /// <summary>
    /// Anything really in the world can be followed, a mob, a player, an item, one of the picked mobs or the admin's own ghost.
    /// Just not the ground itself.
    /// </summary>
    public bool IsFollowable(EntityUid uid)
    {
        return uid.IsValid() &&
               Exists(uid) &&
               !HasComp<MapGridComponent>(uid) &&
               !HasComp<MapComponent>(uid) &&
               Transform(uid).MapID != MapId.Nullspace;
    }

    /// <summary>
    /// Anything that can take damage and isn't one of the picked mobs or the admin can be attacked.
    /// </summary>
    public bool IsAttackable(EntityUid uid, EntityUid admin)
    {
        return uid.IsValid() &&
               uid != admin &&
               Exists(uid) &&
               !Selected.Contains(uid) &&
               HasComp<DamageableComponent>(uid);
    }

    private void ClearOrders()
    {
        var net = new List<NetEntity>();
        foreach (var mob in Selected)
        {
            net.Add(GetNetEntity(mob));
            Paths.Remove(mob);
            Attacks.Remove(mob);
            Follows.Remove(mob);
        }

        RaiseNetworkEvent(new NPCOrderClearRequestEvent(net));
        _popup.PopupCursor(Loc.GetString("npc-orders-cleared", ("count", Selected.Count)));
    }

    /// <summary>
    /// Works out where each picked mob should stand.
    /// A short drag bunches them in a square around the start. A longer drag lines them up from the start
    /// toward the end, spread evenly, and never closer than the minimum spacing.
    /// </summary>
    public List<(EntityUid Mob, Vector2 Position)> GetFormation(MapCoordinates start, MapCoordinates end)
    {
        var result = new List<(EntityUid, Vector2)>();
        var mobs = new List<(EntityUid Mob, Vector2 Pos)>();

        foreach (var mob in Selected)
        {
            if (!TryComp(mob, out TransformComponent? xform) || xform.MapID != start.MapId)
                continue;

            mobs.Add((mob, _transform.GetWorldPosition(xform)));
        }

        if (mobs.Count == 0)
            return result;

        var drag = end.Position - start.Position;
        var length = drag.Length();

        if (length < DragThreshold)
        {
            // Bunch up in a square around the clicked spot, each mob taking the closest free spot
            var cols = (int) MathF.Ceiling(MathF.Sqrt(mobs.Count));
            var rows = (int) MathF.Ceiling(mobs.Count / (float) cols);
            var free = new List<Vector2>();
            for (var i = 0; i < mobs.Count; i++)
            {
                var col = i % cols;
                var row = i / cols;
                free.Add(start.Position + new Vector2(
                    (col - (cols - 1) / 2f) * MinSpacing,
                    ((rows - 1) / 2f - row) * MinSpacing));
            }

            // Mobs furthest away pick last so the close ones don't have to cross through the group
            mobs.Sort((a, b) =>
                Vector2.DistanceSquared(a.Pos, start.Position).CompareTo(Vector2.DistanceSquared(b.Pos, start.Position)));

            foreach (var (mob, pos) in mobs)
            {
                var best = 0;
                for (var i = 1; i < free.Count; i++)
                {
                    if (Vector2.DistanceSquared(pos, free[i]) < Vector2.DistanceSquared(pos, free[best]))
                        best = i;
                }

                result.Add((mob, free[best]));
                free.RemoveAt(best);
            }

            return result;
        }

        // Line them up along the drag. Mobs further along that direction take the far end so nobody crosses over.
        var dir = drag / length;
        var spacing = mobs.Count > 1 ? MathF.Max(MinSpacing, length / (mobs.Count - 1)) : 0f;
        mobs.Sort((a, b) => Vector2.Dot(a.Pos, dir).CompareTo(Vector2.Dot(b.Pos, dir)));

        for (var i = 0; i < mobs.Count; i++)
        {
            result.Add((mobs[i].Mob, start.Position + dir * spacing * i));
        }

        return result;
    }

    #endregion

    private void OnState(NPCOrderStateEvent ev)
    {
        var ok = 0;
        var failed = 0;

        foreach (var state in ev.Mobs)
        {
            var mob = GetEntity(state.Mob);
            if (!Selected.Contains(mob))
                continue;

            if (!state.Ok)
            {
                Remove(mob);
                failed++;
                continue;
            }

            ok++;
            Confirmed.Add(mob);

            var path = new List<EntityCoordinates>();
            foreach (var spot in state.Path)
            {
                path.Add(GetCoordinates(spot));
            }

            Paths[mob] = path;

            if (state.Attack is { } attack && GetEntity(attack) is { Valid: true } attackUid)
                Attacks[mob] = attackUid;
            else
                Attacks.Remove(mob);

            if (state.Follow is { } follow && GetEntity(follow) is { Valid: true } followUid)
                Follows[mob] = followUid;
            else
                Follows.Remove(mob);
        }

        if (!_awaitingPick)
            return;

        _awaitingPick = false;
        if (ok > 0)
            _popup.PopupCursor(Loc.GetString("npc-orders-picked", ("count", Selected.Count)));
        else if (failed > 0)
            _popup.PopupCursor(Loc.GetString("npc-orders-not-ai"));
    }

    private void OnDetached(LocalPlayerDetachedEvent ev)
    {
        DeselectAll();
    }

    private void Remove(EntityUid mob)
    {
        // Tell the server so it stops sending this mob from far away. A deleted mob the server already forgot about.
        if (Selected.Remove(mob) && TryGetNetEntity(mob, out var net))
            RaiseNetworkEvent(new NPCOrderReleaseRequestEvent(new List<NetEntity> { net.Value }));

        Confirmed.Remove(mob);
        Paths.Remove(mob);
        Attacks.Remove(mob);
        Follows.Remove(mob);
    }

    private void DeselectAll()
    {
        // Tell the server so it stops sending these mobs from far away
        if (Selected.Count > 0)
        {
            var net = new List<NetEntity>();
            foreach (var mob in Selected)
            {
                if (TryGetNetEntity(mob, out var netMob))
                    net.Add(netMob.Value);
            }

            if (net.Count > 0)
                RaiseNetworkEvent(new NPCOrderReleaseRequestEvent(net));
        }

        Selected.Clear();
        Confirmed.Clear();
        Paths.Clear();
        Attacks.Clear();
        Follows.Clear();
        BoxStart = null;
        LineStart = null;
        LineClicked = EntityUid.Invalid;
        LineFollow = false;
        _swallowRightUp = false;
        _awaitingPick = false;
    }

    /// <summary>
    /// Where the mouse is in the world right now.
    /// </summary>
    public MapCoordinates MouseMap()
    {
        return _eye.PixelToMap(_input.MouseScreenPosition);
    }

    private bool IsLiveMob(EntityUid uid, EntityUid admin)
    {
        return uid.IsValid() &&
               uid != admin &&
               TryComp<MobStateComponent>(uid, out var state) &&
               state.CurrentState != MobState.Dead;
    }

    /// <summary>
    /// Only admins with the controller switched on get to order mobs around. The server checks again on its side.
    /// </summary>
    private bool CanOrder(out EntityUid admin)
    {
        admin = EntityUid.Invalid;

        if (!Enabled ||
            _player.LocalEntity is not { } local ||
            !_admin.HasFlag(AdminFlags.Admin))
        {
            return false;
        }

        admin = local;
        return true;
    }
}
