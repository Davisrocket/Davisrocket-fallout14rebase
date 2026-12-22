// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/MysteriousStranger/MysteriousStrangerVisionComponent.cs
// #Misfits Add - tracks which mysterious strangers a player can currently perceive.
namespace Content.Server._ft14.Administration.MysteriousStranger;

/// <summary>
/// Placed on a player entity targeted by one or more mysterious strangers. While present and non-empty, the
/// player's eye visibility mask includes <see cref="Content.Shared.Eye.VisibilityFlags.MysteriousStranger"/>
/// (added by <see cref="MysteriousStrangerSystem"/> through GetVisMaskEvent); the flag drops out when the
/// last stranger vanishes.
/// </summary>
[RegisterComponent]
public sealed partial class MysteriousStrangerVisionComponent : Component
{
    /// <summary>
    /// Strangers currently targeting this entity. The component is removed when this empties.
    /// </summary>
    [DataField]
    public HashSet<EntityUid> Strangers = new();
}
