// #Cythisiax Added - tells bystanders about a handed over item, ported from the fork
using Content.Server.Chat.Systems;
using Content.Shared._ft14.OfferItem;
using Content.Shared.Chat;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Server._ft14.OfferItem;

public sealed partial class OfferItemHandoffSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OfferItemComponent, OfferItemGivenEvent>(OnGiven);
    }

    private void OnGiven(Entity<OfferItemComponent> ent, ref OfferItemGivenEvent args)
    {
        var item = Identity.Entity(args.Item, EntityManager);
        var target = Identity.Entity(args.Receiver, EntityManager);

        var others = Filter.PvsExcept(ent, entityManager: EntityManager).RemovePlayerByAttachedEntity(args.Receiver);
        _popup.PopupEntity(Loc.GetString("offer-item-give-other",
                ("user", Identity.Entity(ent, EntityManager)),
                ("item", item),
                ("target", target)),
            ent,
            others,
            true);

        _chat.TrySendInGameICMessage(ent,
            Loc.GetString("misfits-chat-offer-handoff", ("item", item), ("target", target)),
            InGameICChatType.Emote,
            ChatTransmitRange.Normal,
            ignoreActionBlocker: true);
    }
}
