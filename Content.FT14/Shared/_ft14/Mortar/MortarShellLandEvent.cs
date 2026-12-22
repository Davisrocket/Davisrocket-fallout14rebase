using Robust.Shared.Map;

namespace Content.Shared._ft14.Mortar;

[ByRefEvent]
public readonly record struct MortarShellLandEvent(EntityCoordinates Coordinates, EntityUid? Mortar = null);
