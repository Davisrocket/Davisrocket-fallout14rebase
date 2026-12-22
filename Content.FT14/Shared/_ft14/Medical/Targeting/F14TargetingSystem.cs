// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
namespace Content.Shared._ft14.Medical.Targeting;

/// <summary>Takes the zone a player picks, on both sides so the client can predict it.</summary>
public sealed partial class F14TargetingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeAllEvent<F14SelectTargetZoneEvent>(OnSelectZone);
    }

    private void OnSelectZone(F14SelectTargetZoneEvent ev, EntitySessionEventArgs args)
    {
        // Only ever your own body, and only a zone that exists.
        if (ev.Zone > F14TargetZone.FootRight
            || args.SenderSession.AttachedEntity is not { } user
            || !TryComp<F14TargetingComponent>(user, out var targeting)
            || targeting.Zone == ev.Zone)
        {
            return;
        }

        targeting.Zone = ev.Zone;
        Dirty(user, targeting);
    }
}
