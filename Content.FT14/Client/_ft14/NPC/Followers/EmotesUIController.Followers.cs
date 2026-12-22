// #Cythisiax Added - ported from the fork's EmotesMenu follower buttons: a "Followers" ring on the emote wheel
// with Follow / Passive / Hold Position / Neutral, shown only while the player has recruited followers.
using Content.Client.UserInterface.Controls;
using Content.Shared._ft14.NPC;
using Content.Shared._ft14.NPC.Components;
using Robust.Shared.Utility;

namespace Content.Client.UserInterface.Systems.Emotes;

public sealed partial class EmotesUIController
{
    private static readonly SpriteSpecifier FollowersIcon =
        new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/sentient.svg.192dpi.png"));

    private static readonly (FollowerOrderType Order, string Tooltip, string Icon)[] FollowerOrderButtons =
    {
        (FollowerOrderType.Follow, "npc-order-wheel-follow", "/Textures/Interface/VerbIcons/open.svg.192dpi.png"),
        (FollowerOrderType.Passive, "npc-order-wheel-passive", "/Textures/Interface/VerbIcons/lock.svg.192dpi.png"),
        (FollowerOrderType.HoldPosition, "npc-order-wheel-hold-position", "/Textures/Interface/VerbIcons/anchor.svg.192dpi.png"),
        (FollowerOrderType.Neutral, "npc-order-wheel-neutral", "/Textures/Interface/VerbIcons/close.svg.192dpi.png"),
    };

    private IEnumerable<RadialMenuOptionBase> AddFollowerOrderOptions(IEnumerable<RadialMenuOptionBase> models)
    {
        var player = _playerManager.LocalSession?.AttachedEntity;
        if (player == null ||
            !EntityManager.TryGetComponent<FollowerCommanderComponent>(player.Value, out var commander) ||
            commander.FollowerCount <= 0)
        {
            return models;
        }

        var orders = new List<RadialMenuOptionBase>();
        foreach (var (order, tooltip, icon) in FollowerOrderButtons)
        {
            orders.Add(new RadialMenuActionOption<FollowerOrderType>(IssueFollowerOrder, order)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Texture(new ResPath(icon))),
                ToolTip = Loc.GetString(tooltip),
            });
        }

        var list = new List<RadialMenuOptionBase>(models)
        {
            new RadialMenuNestedLayerOption(orders)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(FollowersIcon),
                ToolTip = Loc.GetString("emote-menu-category-followers"),
            },
        };
        return list;
    }

    private void IssueFollowerOrder(FollowerOrderType order)
    {
        EntityManager.RaisePredictiveEvent(new IssueFollowerOrderMessage(order));
    }
}
