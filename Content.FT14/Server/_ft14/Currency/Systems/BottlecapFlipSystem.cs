// #Cythisiax Added - using a single bottlecap in hand flips it like a coin, shown as an emote
using Content.Server.Chat.Systems;
using Content.Shared._ft14.Currency.Components;
using Content.Shared.Chat;
using Content.Shared.Interaction.Events;
using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;

namespace Content.Server._ft14.Currency.Systems;

/// <summary>
/// Flips a lone bottlecap for heads or tails when it is used in hand. Stacks of caps don't flip.
/// </summary>
public sealed partial class BottlecapFlipSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    private static readonly SoundSpecifier FlipSound = new SoundCollectionSpecifier("Coin");

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ConsumableCurrencyComponent, UseInHandEvent>(OnUseInHand);
    }

    private void OnUseInHand(Entity<ConsumableCurrencyComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || ent.Comp.CurrencyType != CurrencyType.Bottlecaps || _stack.GetCount(ent.Owner) != 1)
            return;

        args.Handled = true;

        _audio.PlayPvs(FlipSound, args.User);
        _chat.TrySendInGameICMessage(args.User,
            Loc.GetString(_random.Prob(0.5f) ? "ft14-bottlecap-flip-heads" : "ft14-bottlecap-flip-tails"),
            InGameICChatType.Emote,
            ChatTransmitRange.Normal,
            ignoreActionBlocker: true);
    }
}
