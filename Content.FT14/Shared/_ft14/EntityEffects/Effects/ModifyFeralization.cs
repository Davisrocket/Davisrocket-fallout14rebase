// #Cythisiax Added - ModifyFeralization moved out of Content.FT14/Server/_ft14/EntityEffects/Effects/ModifyFeralization.cs: reagent prototypes are shared, so the client
// must be able to deserialize the effect; its system stays on the server.

using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.EntityEffects.Effects;

/// <summary>
/// Effect that is used to lessen or intensify a ghoul's feral status.
/// </summary>
public sealed partial class ModifyFeralization : EntityEffectBase<ModifyFeralization>
{
    /// <summary>
    /// The change to feral status per metabolization tick
    /// </summary>
    [DataField(required: true)]
    public float Delta;

    /// <summary>
    /// The minimum feral threshold at which the effect will work
    /// </summary>
    [DataField]
    public float MinimumThreshold = 0f;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        // _Misfits/ghoulify.ftl
        return Loc.GetString(
            "reagent-effect-guidebook-modify-feralization",
            ("chance", Probability), ("delta", Delta), ("threshold", MinimumThreshold));
    }
}
