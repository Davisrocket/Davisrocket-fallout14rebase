// #Cythisiax Added - gate that decides whether a Wizden trait may be taken. Runs the trait's Requirements list the way
// JobRequirements.TryRequirementsMet does, plus the trait-only checks that need the job and the other selected traits.
// Null context fields mean "not known at this point" (lobby has no job, profile save has no playtime), and requirements
// that need an unknown field pass; the authoritative check is the spawn-time one in TraitSystem.
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using Content.Shared._ft14.Roles;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Traits;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Traits;

/// <summary>
/// What a trait is being gated against. Any null/absent field makes the requirements that need it pass.
/// </summary>
public readonly record struct TraitGateContext(
    string? JobId,
    HumanoidCharacterProfile? Profile,
    IReadOnlySet<string>? SelectedTraits,
    IReadOnlyDictionary<string, TimeSpan>? PlayTimes);

/// <summary>
/// A requirement that needs the trait-picking context (job, other selected traits) and not only the profile.
/// </summary>
public interface ITraitGateRequirement
{
    bool CheckTrait(string traitId,
        TraitGateContext ctx,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason);
}

public static class TraitRequirementGate
{
    private static readonly IReadOnlyDictionary<string, TimeSpan> NoPlayTimes = new Dictionary<string, TimeSpan>();

    /// <summary>
    /// Returns true when every requirement on the trait passes in the given context.
    /// </summary>
    public static bool TryMet(TraitPrototype trait,
        TraitGateContext ctx,
        IEntityManager entManager,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = null;
        foreach (var requirement in trait.Requirements)
        {
            if (!Met(requirement, trait.ID, ctx, entManager, protoManager, out reason))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Builds the context for a whole profile: its job (may be null), its own selected traits and playtimes (may be null).
    /// </summary>
    public static TraitGateContext ForProfile(string? jobId,
        HumanoidCharacterProfile profile,
        IReadOnlyDictionary<string, TimeSpan>? playTimes)
    {
        var selected = profile.TraitPreferences.Select(t => t.Id).ToHashSet();
        return new TraitGateContext(jobId, profile, selected, playTimes);
    }

    private static bool Met(JobRequirement requirement,
        string traitId,
        TraitGateContext ctx,
        IEntityManager entManager,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        switch (requirement)
        {
            case CharacterLogicOrRequirement logicOr:
            {
                // Mirrors CharacterLogicOrRequirement.Check, but the children get the trait context too.
                var anyPassed = false;
                var sb = new StringBuilder();
                foreach (var child in logicOr.Requirements)
                {
                    if (Met(child, traitId, ctx, entManager, protoManager, out var childReason))
                    {
                        anyPassed = true;
                        break;
                    }

                    sb.Append("\n  ");
                    sb.Append(childReason.ToMarkup());
                }

                var satisfied = logicOr.Inverted ? !anyPassed : anyPassed;
                reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-logic-or-requirement",
                    ("inverted", logicOr.Inverted),
                    ("options", sb.ToString())));
                return satisfied;
            }

            case ITraitGateRequirement gate:
                return gate.CheckTrait(traitId, ctx, protoManager, out reason);

            case CharacterOverallTimeRequirement when ctx.PlayTimes is null:
                // Playtime is not known here (lobby, profile save); the spawn-time check enforces it.
                reason = null;
                return true;

            default:
                return requirement.Check(entManager, protoManager, ctx.Profile, ctx.PlayTimes ?? NoPlayTimes, out reason);
        }
    }
}
