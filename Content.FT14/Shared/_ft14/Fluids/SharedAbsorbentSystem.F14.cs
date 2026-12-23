using Content.Shared.Decals;
using Content.Shared.Timing.Components;
using Robust.Shared.Map;

namespace Content.Shared.Fluids;

// #Cythisiax Added - mops wipe blood stains and other cleanable decals off the floor, like live
public abstract partial class SharedAbsorbentSystem
{
    /// <summary>
    /// How far from the clicked spot stains get wiped, in tiles.
    /// </summary>
    private const float DecalCleanRange = 0.75f;

    [Dependency] private SharedDecalSystem _decals = default!;

    /// <summary>
    /// Wipes the stains around a spot as its own mop stroke, with the mop's sound and delay.
    /// </summary>
    private bool TryMopDecals(Entity<AbsorbentComponent> absorbEnt, EntityUid user, EntityCoordinates coordinates)
    {
        TryComp<UseDelayComponent>(absorbEnt, out var useDelay);
        if (useDelay != null && _useDelay.IsDelayed((absorbEnt.Owner, useDelay)))
            return false;

        if (!TryCleanDecals(coordinates))
            return false;

        _audio.PlayPredicted(absorbEnt.Comp.PickupSound, coordinates, user);

        if (useDelay != null)
            _useDelay.TryResetDelay((absorbEnt.Owner, useDelay));

        return true;
    }

    /// <summary>
    /// Wipes cleanable decals around a spot. Decals are grid data, so this also works on bare floor.
    /// </summary>
    /// <returns>True if anything was wiped.</returns>
    private bool TryCleanDecals(EntityCoordinates coordinates)
    {
        if (!coordinates.IsValid(EntityManager) || _transform.GetGrid(coordinates) is not { } grid)
            return false;

        var position = _transform.WithEntityId(coordinates, grid).Position;
        var cleaned = false;
        foreach (var (index, _) in _decals.GetDecalsInRange(grid, position, DecalCleanRange, decal => decal.Cleanable))
        {
            cleaned |= _decals.RemoveDecal(grid, index);
        }

        return cleaned;
    }
}
