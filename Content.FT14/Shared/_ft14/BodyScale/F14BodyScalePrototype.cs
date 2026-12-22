// #Cythisiax Added - Fallout14 height and weight sliders. How tall and broad each species may be, as a sprite scale
// (1 is the sprite as drawn). The id is the species id; species without their own entry use "Default".
// Ranges are the fork's old species values.
using System.Numerics;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.BodyScale;

[Prototype]
public sealed partial class F14BodyScalePrototype : IPrototype
{
    public const string DefaultId = "Default";

    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField] public float MinHeight = 0.75f;
    [DataField] public float DefaultHeight = 1f;
    [DataField] public float MaxHeight = 1.25f;
    [DataField] public float MinWidth = 0.7f;
    [DataField] public float DefaultWidth = 1f;
    [DataField] public float MaxWidth = 1.3f;

    /// <summary>Height in cm at the default height, for the editor's readout.</summary>
    [DataField] public float AverageHeight = 176f;

    /// <summary>Weight in kg at the default height and width, for the editor's readout.</summary>
    [DataField] public float AverageWeight = 75f;

    /// <summary>A species whose size can't be changed. It gets no sliders and its sprite is left alone.</summary>
    public bool Fixed => MaxHeight - MinHeight < 0.001f && MaxWidth - MinWidth < 0.001f;

    public Vector2 Default => new(DefaultWidth, DefaultHeight);

    // #Cythisiax Added - the fork's species SizeRatio: how far height and width may drift apart (height / width stays
    // between 1 / SizeRatio and SizeRatio), so nobody can be super thin and tall or super broad and short
    [DataField] public float SizeRatio = 1.2f;

    /// <summary>
    /// The scale kept inside this species' range and height/width ratio. X is width, Y is height.
    /// The side that was just moved (<paramref name="heightLeads"/>) wins, the other one is pulled along.
    /// </summary>
    public Vector2 Clamp(float height, float width, bool heightLeads = true)
    {
        if (!float.IsFinite(height))
            height = DefaultHeight;
        if (!float.IsFinite(width))
            width = DefaultWidth;

        height = Math.Clamp(height, MinHeight, MaxHeight);
        width = Math.Clamp(width, MinWidth, MaxWidth);

        var ratio = SizeRatio > 1f ? SizeRatio : 1f;
        var current = height / width;
        if (current < 1f / ratio || current > ratio)
        {
            var limit = current < 1f / ratio ? 1f / ratio : ratio;
            if (heightLeads)
                width = height / limit;
            else
                height = width * limit;

            height = Math.Clamp(height, MinHeight, MaxHeight);
            width = Math.Clamp(width, MinWidth, MaxWidth);
        }

        return new Vector2(width, height);
    }

    public float HeightCm(float height) => AverageHeight * height / DefaultHeight;

    public float WeightKg(float height, float width) => AverageWeight * height / DefaultHeight * width / DefaultWidth;

    public static F14BodyScalePrototype For(IPrototypeManager prototypes, string species)
    {
        if (prototypes.TryIndex<F14BodyScalePrototype>(species, out var own))
            return own;
        return prototypes.Index<F14BodyScalePrototype>(DefaultId);
    }
}
