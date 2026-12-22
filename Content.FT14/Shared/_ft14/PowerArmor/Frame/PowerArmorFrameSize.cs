// #Cythisiax Added - How much bigger things are drawn on a power armour frame than on a person.
using System.Numerics;

namespace Content.Shared._ft14.PowerArmor.Frame;

/// <summary>
/// Suit, helmet, head and in-hand sprites are drawn for a person, whose shoulders sit at 25 of 32 pixels. The frame's
/// sit at 29. Those layers are enlarged to match, around the feet so they still stand on the same spot.
/// Shared, because shots start at the tip of the drawn barrel.
/// </summary>
public static class PowerArmorFrameSize
{
    /// <summary>How much a layer made for a person is enlarged on the frame.</summary>
    public const float LayerScale = 1.16f;

    /// <summary>Scale of the whole frame sprite. Keep the same as the Sprite scale in frame.yml.</summary>
    public const float SpriteScale = 1.2f;

    /// <summary>The feet are at the bottom edge of the sprite, half a tile under its centre.</summary>
    private const float FeetDepth = 0.5f;

    /// <summary>Where a layer offset on a person ends up as a layer offset on the frame.</summary>
    public static Vector2 LayerOffset(Vector2 offset)
    {
        return offset * LayerScale + new Vector2(0f, FeetDepth * (LayerScale - 1f));
    }

    /// <summary>Where a point drawn on a person, in tiles from their middle, is drawn on the frame.</summary>
    public static Vector2 DrawnPoint(Vector2 point)
    {
        return LayerOffset(point) * SpriteScale;
    }
}
