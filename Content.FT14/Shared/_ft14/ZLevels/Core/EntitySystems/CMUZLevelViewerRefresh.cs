// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/EntitySystems/CMUZLevelViewerRefresh.cs @ 6b9050983c; see ATTRIBUTION.md
using Content.Shared._ft14.ZLevels.Core.Components;

namespace Content.Shared._ft14.ZLevels.Core.EntitySystems;

public static class CMUZLevelViewerRefresh
{
    public static bool ShouldRefreshViewerForNetwork(EntityUid? viewerMap, CMUZLevelsNetworkComponent network)
    {
        return viewerMap is { } map && network.ZLevelByEntity.ContainsKey(map);
    }
}
