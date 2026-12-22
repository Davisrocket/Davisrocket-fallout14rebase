// #Cythisiax Added - draws the picked AI mobs, their paths, the pick box and the line up preview
using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client._ft14.NPC.Routes;

/// <summary>
/// Only the admin doing the ordering sees this.
/// Each picked mob gets a ring with a line through every stop it still has.
/// A red line points at what it's attacking and a blue line at what it's following.
/// While Ctrl left dragging the pick box is drawn, and while right dragging a dot shows where each mob will stand.
/// </summary>
public sealed class NPCOrderOverlay : Overlay
{
    private readonly IEntityManager _entMan;
    private readonly NPCOrderSystem _orders;
    private readonly SharedTransformSystem _transform;

    // Yellow while waiting on the server, green once it says the mob can take orders
    private static readonly Color PendingColor = Color.Yellow;
    private static readonly Color ReadyColor = Color.LimeGreen;
    private static readonly Color BoxColor = Color.LimeGreen;
    private static readonly Color PreviewColor = Color.Cyan;
    private static readonly Color AttackColor = Color.Red;
    private static readonly Color FollowColor = Color.DeepSkyBlue;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public NPCOrderOverlay(IEntityManager entMan, NPCOrderSystem orders, SharedTransformSystem transform)
    {
        _entMan = entMan;
        _orders = orders;
        _transform = transform;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _orders.Selected.Count > 0 || _orders.BoxStart != null;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;

        foreach (var mob in _orders.Selected)
        {
            if (!_entMan.TryGetComponent<TransformComponent>(mob, out var xform) || xform.MapID != args.MapId)
                continue;

            var color = _orders.Confirmed.Contains(mob) ? ReadyColor : PendingColor;
            var mobPos = _transform.GetWorldPosition(xform);

            // The pick ring
            handle.DrawCircle(mobPos, 0.65f, color.WithAlpha(0.2f));
            handle.DrawCircle(mobPos, 0.65f, color, false);

            // A red line to whatever the mob was told to attack, with a ring around it
            if (_orders.Attacks.TryGetValue(mob, out var target) &&
                _entMan.TryGetComponent<TransformComponent>(target, out var targetXform) &&
                targetXform.MapID == args.MapId)
            {
                var targetPos = _transform.GetWorldPosition(targetXform);
                handle.DrawLine(mobPos, targetPos, AttackColor.WithAlpha(0.5f));
                handle.DrawCircle(targetPos, 0.7f, AttackColor, false);
            }

            // A blue line to whatever the mob is following, with a ring around it
            if (_orders.Follows.TryGetValue(mob, out var lead) &&
                _entMan.TryGetComponent<TransformComponent>(lead, out var leadXform) &&
                leadXform.MapID == args.MapId)
            {
                var leadPos = _transform.GetWorldPosition(leadXform);
                handle.DrawLine(mobPos, leadPos, FollowColor.WithAlpha(0.5f));
                handle.DrawCircle(leadPos, 0.8f, FollowColor, false);
            }

            if (!_orders.Paths.TryGetValue(mob, out var path))
                continue;

            // The path, from the mob through each stop, with a dot on every stop
            var last = mobPos;
            foreach (var spot in path)
            {
                var map = _transform.ToMapCoordinates(spot, logError: false);
                if (map.MapId != args.MapId)
                    continue;

                handle.DrawLine(last, map.Position, color.WithAlpha(0.5f));
                handle.DrawCircle(map.Position, 0.15f, color);
                last = map.Position;
            }
        }

        var mouse = _orders.MouseMap();
        if (mouse.MapId != args.MapId)
            return;

        // The Ctrl left drag pick box
        if (_orders.BoxStart is { } boxStart && boxStart.MapId == args.MapId)
        {
            var box = Box2.FromTwoPoints(boxStart.Position, mouse.Position);
            handle.DrawRect(box, BoxColor.WithAlpha(0.1f));
            handle.DrawRect(box, BoxColor, false);
        }

        // The right drag preview, a line along the drag and a ring where each mob will end up
        if (_orders.LineStart is { } lineStart && lineStart.MapId == args.MapId)
        {
            // Still holding on something without dragging, so show it'll be attacked, or followed with Alt
            if ((mouse.Position - lineStart.Position).Length() < 0.75f &&
                _entMan.TryGetComponent<TransformComponent>(_orders.LineClicked, out var clickedXform) &&
                clickedXform.MapID == args.MapId)
            {
                if (_orders.LineFollow && _orders.IsFollowable(_orders.LineClicked))
                {
                    handle.DrawCircle(_transform.GetWorldPosition(clickedXform), 0.8f, FollowColor.WithAlpha(0.2f));
                    return;
                }

                if (!_orders.LineFollow && _orders.IsAttackable(_orders.LineClicked, _orders.Admin))
                {
                    handle.DrawCircle(_transform.GetWorldPosition(clickedXform), 0.7f, AttackColor.WithAlpha(0.2f));
                    return;
                }
            }

            handle.DrawLine(lineStart.Position, mouse.Position, PreviewColor.WithAlpha(0.6f));

            foreach (var (_, pos) in _orders.GetFormation(lineStart, mouse))
            {
                handle.DrawCircle(pos, 0.4f, PreviewColor.WithAlpha(0.15f));
                handle.DrawCircle(pos, 0.4f, PreviewColor, false);
            }
        }
    }
}
