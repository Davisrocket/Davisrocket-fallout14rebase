// #Cythisiax Added - jump and spin emotes, ported from fork Content.Server/Emoting/AnimatedEmotesSystem.cs
using Content.Shared._ft14.Emoting;
using Content.Shared.Chat;
using Content.Shared.Humanoid;
using Robust.Shared.Player;

namespace Content.Server._ft14.Emoting;

public sealed partial class F14AnimatedEmoteSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HumanoidProfileComponent, EmoteEvent>(OnEmote);
    }

    private void OnEmote(Entity<HumanoidProfileComponent> ent, ref EmoteEvent args)
    {
        F14EmoteAnimation animation;
        switch (args.Emote.ID)
        {
            case "Jump":
                animation = F14EmoteAnimation.Jump;
                break;
            case "Spin":
                animation = F14EmoteAnimation.Spin;
                break;
            default:
                return;
        }

        RaiseNetworkEvent(new F14AnimatedEmoteEvent(GetNetEntity(ent.Owner), animation), Filter.Pvs(ent.Owner));
    }
}
