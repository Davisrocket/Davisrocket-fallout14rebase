// #Cythisiax Added - GhoulReversalEffect moved out of Content.FT14/Server/_ft14/EntityEffects/Effects/GhoulReversal/GhoulReversalEffect.cs: reagent prototypes are shared, so the client
// must be able to deserialize the effect; its system stays on the server.

using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.EntityEffects.Effects;

/// <summary>
/// Reagent effect that reverses a ghoul back into a human, but only if they were
/// ghoulified within the configured time window (default 12 real hours).
/// Round-start ghouls (no GhoulificationTimeComponent) are permanently blocked.
/// </summary>
public sealed partial class GhoulReversalEffect : EntityEffectBase<GhoulReversalEffect>
{
    /// <summary>
    /// Species IDs this effect can reverse.
    /// </summary>
    [DataField]
    public List<string> GhoulSpecies = new() { "Ghoul", "GhoulGlowing" };

    /// <summary>
    /// Species to revert to.
    /// </summary>
    [DataField]
    public string TargetSpecies = "Human";

    /// <summary>
    /// Whether to update the character's database profile so the reversal persists across rounds.
    /// Currently unused in practice: ghouls do not persist across rounds.
    /// </summary>
    [DataField]
    public bool UpdateDatabaseProfile = false;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("reagent-effect-guidebook-ghoul-reversal", ("chance", Probability));
}
