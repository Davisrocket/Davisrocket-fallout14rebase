// #Misfits Change /Add:/ Passive drug ambience text effect
// #Cythisiax Edited - the effect is a Wizden entity effect (Content.Shared._ft14.EntityEffects.AmbientDrugFlavorText);
// this server system sends the line, since chat is server-only.
using Content.Server.Chat.Managers;
using Content.Shared._ft14.EntityEffects;
using Content.Shared.Chat;
using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._ft14.DrugEffects;

public sealed partial class AmbientDrugFlavorTextEffectSystem : EntityEffectSystem<MobStateComponent, AmbientDrugFlavorText>
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedPlayerManager _player = default!;

    protected override void Effect(Entity<MobStateComponent> ent, ref EntityEffectEvent<AmbientDrugFlavorText> args)
    {
        var effect = args.Effect;
        if (effect.MessageKeys.Count == 0 || !_player.TryGetSessionByEntity(ent, out var session))
            return;

        var cooldowns = EnsureComp<DrugAmbienceCooldownComponent>(ent);
        var cooldownId = string.IsNullOrWhiteSpace(effect.CooldownId)
            ? $"{nameof(AmbientDrugFlavorText)}:{string.Join("|", effect.MessageKeys)}"
            : effect.CooldownId;

        if (cooldowns.NextAllowedById.TryGetValue(cooldownId, out var nextAllowed) && nextAllowed > _timing.CurTime)
            return;

        cooldowns.NextAllowedById[cooldownId] = _timing.CurTime + TimeSpan.FromSeconds(effect.Cooldown);

        var text = Loc.GetString(_random.Pick(effect.MessageKeys));
        _chat.ChatMessageToOne(ChatChannel.Local, text, text, EntityUid.Invalid, false, session.Channel);
    }
}
