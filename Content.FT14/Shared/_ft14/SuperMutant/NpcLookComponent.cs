// #Cythisiax Added - the fork gave every super mutant NPC rank a humanoidProfile prototype (skin colour, eye colour, height, width).
// Wizden's profile has no height or width and nothing reads a profile prototype by id, so each rank carries its look here instead.
using System.Numerics;
using Robust.Shared.Maths;

namespace Content.Shared._ft14.SuperMutant;

/// <summary>
/// Sits on NPC mutants and nightkin built on the real body. When the mob is created the server tints its organs with
/// <see cref="SkinColor"/> and <see cref="EyeColor"/> and sets the drawn size to <see cref="Scale"/>.
/// </summary>
[RegisterComponent]
public sealed partial class NpcLookComponent : Component
{
    /// <summary>
    /// Skin colour of every skin organ. Null keeps the species default.
    /// </summary>
    [DataField]
    public Color? SkinColor;

    /// <summary>
    /// Eye colour. Null keeps the species default.
    /// </summary>
    [DataField]
    public Color? EyeColor;

    /// <summary>
    /// Drawn size, 1 is the same size as a player mutant. Only the sprite is scaled, not the hitbox.
    /// </summary>
    [DataField]
    public Vector2 Scale = Vector2.One;
}
