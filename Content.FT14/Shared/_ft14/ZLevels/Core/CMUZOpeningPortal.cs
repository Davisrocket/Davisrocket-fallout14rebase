// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/CMUZOpeningPortal.cs @ 6b9050983c; see ATTRIBUTION.md
using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.Shared._ft14.ZLevels.Core;

/// <summary>A real tile aperture. Grid and Tile identify it; Center and Distance are query results.</summary>
public readonly record struct CMUZOpeningPortal(EntityUid Grid, Vector2i Tile, Vector2 Center, float Distance);
