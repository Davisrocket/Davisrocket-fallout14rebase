// #Cythisiax Added - F14 character-profile job requirements (EE CharacterSexRequirement and friends) ported onto
// Wizden's JobRequirement base so the fork's job YAML loads unchanged. Each Check() mirrors the fork's IsValid().
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using Content.Shared.CCVar;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Localizations;
using Content.Shared.Players.PlayTimeTracking;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Roles;

/// <summary>
/// Requires the character's sex to be (or not be) a given value.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterSexRequirement : JobRequirement
{
    [DataField(required: true)]
    public Sex Sex;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var sexName = Loc.GetString($"humanoid-profile-editor-sex-{Sex.ToString().ToLower()}-text");
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-sex-requirement",
            ("inverted", Inverted),
            ("sex", sexName)));

        if (profile is null) // ghost role selection, nothing to check
            return true;

        var matches = profile.Sex == Sex;
        return Inverted ? !matches : matches;
    }
}

/// <summary>
/// Requires the character's pronouns (gender) to be (or not be) a given value.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterGenderRequirement : JobRequirement
{
    [DataField(required: true)]
    public Gender Gender;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var genderName = Loc.GetString($"humanoid-profile-editor-pronouns-{Gender.ToString().ToLower()}-text");
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-gender-requirement",
            ("inverted", Inverted),
            ("gender", genderName)));

        if (profile is null)
            return true;

        var matches = profile.Gender == Gender;
        return Inverted ? !matches : matches;
    }
}

/// <summary>
/// Requires the character to be (or not be) one of a list of species. Wizden's SpeciesRequirement takes a set;
/// this keeps the fork's list-based YAML shape.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterSpeciesRequirement : JobRequirement
{
    [DataField(required: true)]
    public List<ProtoId<SpeciesPrototype>> Species = new();

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        const string color = "green";
        var names = string.Join($"[/color], [color={color}]",
            Species.Select(s => Loc.GetString(protoManager.Index(s).Name)));
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-species-requirement",
            ("inverted", Inverted),
            ("species", $"[color={color}]{names}[/color]")));

        if (profile is null)
            return true;

        var matches = Species.Contains(profile.Species);
        return Inverted ? !matches : matches;
    }
}

/// <summary>
/// Requires the character's overall playtime to fall within [Min, Max].
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterOverallTimeRequirement : JobRequirement
{
    [DataField]
    public TimeSpan Min = TimeSpan.MinValue;

    [DataField]
    public TimeSpan Max = TimeSpan.MaxValue;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var overall = playTimes.GetValueOrDefault(PlayTimeTrackingShared.TrackerOverall);
        var inRange = overall >= Min && overall <= Max;
        var satisfied = Inverted ? !inRange : inRange;

        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-overall-time-requirement",
            ("inverted", Inverted),
            ("min", Min == TimeSpan.MinValue ? "0" : ContentLocalizationManager.FormatPlaytime(Min)),
            ("max", Max == TimeSpan.MaxValue ? "-" : ContentLocalizationManager.FormatPlaytime(Max))));

        return satisfied;
    }
}

/// <summary>
/// Passes when at least one nested requirement passes (EE CharacterLogicOrRequirement).
/// Inverted flips the result: passes only when none of the nested requirements pass.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterLogicOrRequirement : JobRequirement
{
    [DataField]
    public List<JobRequirement> Requirements { get; private set; } = new();

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var anyPassed = false;
        var sb = new StringBuilder();
        foreach (var requirement in Requirements)
        {
            if (requirement.Check(entManager, protoManager, profile, playTimes, out var childReason))
            {
                anyPassed = true;
                break;
            }

            sb.Append("\n  ");
            sb.Append(childReason.ToMarkup());
        }

        var satisfied = Inverted ? !anyPassed : anyPassed;
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-logic-or-requirement",
            ("inverted", Inverted),
            ("options", sb.ToString())));

        return satisfied;
    }
}

/// <summary>
/// EE CharacterWhitelistRequirement. Wizden enforces the server whitelist at connection time (ConnectionManager),
/// so a connected player already satisfies the non-inverted form whenever whitelist.enabled is on. The inverted
/// form can only be met while the whitelist is disabled.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterWhitelistRequirement : JobRequirement
{
    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-whitelist-requirement",
            ("inverted", Inverted)));

        var enabled = IoCManager.Resolve<IConfigurationManager>().GetCVar(CCVars.WhitelistEnabled);
        return Inverted ? !enabled : true;
    }
}

/// <summary>
/// Requires at least Min players to be connected before the job can be picked (EE MinPlayersRequirement).
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class MinPlayersRequirement : JobRequirement
{
    [DataField(required: true)]
    public int Min;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-minPlayers-requirement",
            ("min", Min)));

        var count = IoCManager.Resolve<ISharedPlayerManager>().PlayerCount;
        return count >= Min;
    }
}
