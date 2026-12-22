// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Edited - only the Speak effect needs a server hook now; flammable, popup, emote, health change,
// ignite, electrocute and polymorph are Wizden's own entity effects (convert.py maps the YAML onto them).

using Content.Server.Chat.Systems;
using Content.Shared._ft14.EntityEffects;
using Content.Shared.Chat;
using Content.Shared.Speech;

namespace Content.Server._ft14.Genetics.EntityEffects;

public sealed partial class GeneticsEffectEventSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SpeechComponent, GeneticsSpeakEffectEvent>(OnSpeak);
    }

    private void OnSpeak(Entity<SpeechComponent> ent, ref GeneticsSpeakEffectEvent args)
    {
        _chat.TrySendInGameICMessage(ent, args.Message, InGameICChatType.Speak, hideChat: args.HideChat);
    }
}
