// #Cythisiax Added - ported from fork Content.Shared/Overlays/BaseOverlayComponent.cs
using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Maths;

namespace Content.Shared._ft14.Overlays.Switchable;

/// <summary>
/// Shared shader tuning fields for switchable vision overlays.
/// </summary>
public abstract partial class BaseOverlayComponent : Component
{
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public virtual Vector3 Tint { get; set; } = new(0.3f, 0.3f, 0.3f);

    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public virtual float Strength { get; set; } = 2f;

    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public virtual float Noise { get; set; } = 0.5f;

    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public virtual Color Color { get; set; } = Color.White;
}
