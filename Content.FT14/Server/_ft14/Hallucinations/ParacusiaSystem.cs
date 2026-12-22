// #Cythisiax Added - ported from fork Content.Server/_Misfits/Hallucinations/ParacusiaSystem.cs
// #Misfits Add - Server-side Paracusia perk driver. Tracks time-alive and updates the
// shared HallucinationsComponent through HallucinationsSystem so the perk reuses the
// same chat / audio / phantom infrastructure as Stealth Boy radiation.
using Content.Shared._ft14.Hallucinations;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Hallucinations;

public sealed partial class ParacusiaSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private HallucinationsSystem _hallucinations = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MisfitsParacusiaComponent, ComponentStartup>(OnStartup);
    }

    private void OnStartup(Entity<MisfitsParacusiaComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.StartTime = _timing.CurTime;
        // Tier 1 starts immediately so the perk has at least passive flavor popups.
        ent.Comp.CurrentLevel = 1;
        _hallucinations.RefreshIntensity(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MisfitsParacusiaComponent>();
        while (query.MoveNext(out var uid, out var paracusia))
        {
            var aliveSeconds = (float)(now - paracusia.StartTime).TotalSeconds;
            var newLevel = 0;
            for (var i = paracusia.TierThresholds.Length - 1; i >= 1; i--)
            {
                if (aliveSeconds >= paracusia.TierThresholds[i])
                {
                    newLevel = i;
                    break;
                }
            }

            if (newLevel == paracusia.CurrentLevel)
                continue;

            paracusia.CurrentLevel = newLevel;
            _hallucinations.RefreshIntensity(uid);
        }
    }
}
