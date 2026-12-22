// #Cythisiax Added - raises ZLevelSupportChangedEvent the way CMU's ZLevelSupportSystem does
// (ColonialMarines14 Content.CMU/Server/ZLevelBuilding/ZLevelSupportSystem.cs @ 6b9050983c; see ATTRIBUTION.md),
// without CMU's structural collapse graph, so bodies resting on a wall top wake up and fall when it goes.
using Content.Shared._ft14.ZLevels.Building;

namespace Content.Server._ft14.ZLevels.Building;

public sealed partial class ZLevelWallSupportEventsSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ZLevelWallSupportComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ZLevelWallSupportComponent, AnchorStateChangedEvent>(OnAnchorChanged);
    }

    private void OnShutdown(Entity<ZLevelWallSupportComponent> ent, ref ComponentShutdown args)
    {
        if (!Transform(ent).Anchored)
            return;

        var ev = new ZLevelSupportChangedEvent(ent.Owner);
        RaiseLocalEvent(ref ev);
    }

    private void OnAnchorChanged(Entity<ZLevelWallSupportComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (args.Anchored)
            return;

        var ev = new ZLevelSupportChangedEvent(ent.Owner);
        RaiseLocalEvent(ref ev);
    }
}
