// #Cythisiax Added - Sizes everything drawn on a power armour frame to the frame.
using System.Numerics;
using Content.Shared._ft14.PowerArmor.Frame;
using Robust.Client.GameObjects;

namespace Content.Client._ft14.PowerArmor;

/// <summary>Applies <see cref="PowerArmorFrameSize"/> to sprite layers.</summary>
public static class PowerArmorFrameScale
{
    /// <summary>Enlarges a layer from the scale and offset it has on a person. Pass those, not the enlarged values.</summary>
    public static void Apply(SpriteSystem system, Entity<SpriteComponent?> sprite, int index, Vector2 scale, Vector2 offset)
    {
        system.LayerSetScale(sprite, index, scale * PowerArmorFrameSize.LayerScale);
        system.LayerSetOffset(sprite, index, PowerArmorFrameSize.LayerOffset(offset));
    }
}
