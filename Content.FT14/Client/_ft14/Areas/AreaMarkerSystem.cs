using Content.Shared._ft14.Areas;
using Robust.Client.GameObjects;

namespace Content.Client._ft14.Areas;

public sealed partial class AreaMarkerSystem : EntitySystem // #Cythisiax Edited - systems are partial (RA0049)
{
    private bool _areaMarkersVisible;

    public bool AreaMarkersVisible
    {
        get => _areaMarkersVisible;
        set
        {
            _areaMarkersVisible = value;
            UpdateAreaMarkers();
        }
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AreaMarkerComponent, ComponentStartup>(OnStartup);
    }

    private void OnStartup(EntityUid uid, AreaMarkerComponent marker, ComponentStartup args)
    {
        UpdateVisibility(uid);
    }

    private void UpdateVisibility(EntityUid uid)
    {
        if (TryComp(uid, out SpriteComponent? sprite)) // #Cythisiax Fixed - RA0045 proxy method
        {
            sprite.Visible = AreaMarkersVisible;
        }
    }

    private void UpdateAreaMarkers()
    {
        var query = AllEntityQuery<AreaMarkerComponent>();

        while (query.MoveNext(out var uid, out _))
        {
            UpdateVisibility(uid);
        }
    }
}
