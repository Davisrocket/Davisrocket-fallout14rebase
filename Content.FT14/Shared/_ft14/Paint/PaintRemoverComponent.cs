// #Cythisiax Added - ported from fork Content.Shared/Paint/PaintRemoverComponent.cs
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Paint;

///  Removes paint from an entity that was painted with spray paint
[RegisterComponent, NetworkedComponent]
[Access(typeof(PaintRemoverSystem))]
public sealed partial class PaintRemoverComponent : Component
{
    /// Sound played when target is cleaned
    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/Fluids/watersplash.ogg");

    [DataField]
    public float CleanDelay = 2f;
}
