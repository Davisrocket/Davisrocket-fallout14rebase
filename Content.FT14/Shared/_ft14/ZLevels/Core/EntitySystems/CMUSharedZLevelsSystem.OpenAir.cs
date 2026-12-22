// #Cythisiax Added - z-level lookups that see through levels holding only building upper floors (fork MZSharedSystem TryMapDownView / TryMapOffsetOpenAir)
using System.Diagnostics.CodeAnalysis;
using Content.Shared._ft14.ZLevels.Core.Components;
using JetBrains.Annotations;

namespace Content.Shared._ft14.ZLevels.Core.EntitySystems;

public abstract partial class CMUSharedZLevelsSystem
{
    /// <summary>
    /// The first level below that is not just building upper floors. Sky views render this one, so a
    /// pilot over a town sees the streets and not the third storeys of the tall buildings.
    /// </summary>
    [PublicAPI]
    public bool TryMapDownView(Entity<CMUZLevelMapComponent?> inputMapUid,
        [NotNullWhen(true)] out Entity<CMUZLevelMapComponent>? belowMapUid)
    {
        return TryMapOffsetOpenAir(inputMapUid, -1, out belowMapUid);
    }

    /// <summary>
    /// Like TryMapOffset by one step up or down, but skips levels that only hold building upper floors.
    /// Used by flying craft so they go from the ground straight to the open sky and back.
    /// </summary>
    [PublicAPI]
    public bool TryMapOffsetOpenAir(Entity<CMUZLevelMapComponent?> inputMapUid, int direction,
        [NotNullWhen(true)] out Entity<CMUZLevelMapComponent>? outputMapUid)
    {
        outputMapUid = null;
        var step = direction >= 0 ? 1 : -1;
        var current = inputMapUid;
        // a network never holds more than a handful of levels, the cap only guards a broken loop
        for (var i = 0; i < 16; i++)
        {
            if (!TryMapOffset(current, step, out var next))
                return false;

            if (!HasComp<CMUZLevelInteriorComponent>(next.Value.Owner))
            {
                outputMapUid = next;
                return true;
            }

            current = (next.Value.Owner, next.Value.Comp);
        }

        return false;
    }
}
