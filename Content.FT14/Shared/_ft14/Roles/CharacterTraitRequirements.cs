// #Cythisiax Added - trait-only character requirements ported from the fork (EE CharacterJobRequirement,
// CharacterDepartmentRequirement, CharacterTraitRequirement, CharacterSpecialRequirement, CharacterItemGroupRequirement).
// They need the trait-picking context, so they implement ITraitGateRequirement; the plain Check() is the profile-only
// fallback and passes when no job or trait set is known.
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._ft14.Special;
using Content.Shared._ft14.Traits;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Traits;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Roles;

/// <summary>
/// Requires the job being played to be (or, inverted, not be) one of a list of jobs.
/// Passes while no job is known (lobby), so the spawn-time check is the one that enforces it.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterJobRequirement : JobRequirement, ITraitGateRequirement
{
    [DataField(required: true)]
    public List<ProtoId<JobPrototype>> Jobs = new();

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        return CheckTrait(string.Empty, new TraitGateContext(null, profile, null, playTimes), protoManager, out reason);
    }

    public bool CheckTrait(string traitId,
        TraitGateContext ctx,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var jobNames = string.Join(", ", Jobs.Select(j => j.Id));
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-job-requirement",
            ("inverted", Inverted),
            ("jobs", jobNames)));

        if (ctx.JobId is null)
            return true;

        var matches = Jobs.Any(j => j.Id == ctx.JobId);
        return Inverted ? !matches : matches;
    }
}

/// <summary>
/// Requires the job being played to be in (or, inverted, outside) one of a list of departments.
/// Membership is read from each DepartmentPrototype's role list.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterDepartmentRequirement : JobRequirement, ITraitGateRequirement
{
    [DataField(required: true)]
    public List<ProtoId<DepartmentPrototype>> Departments = new();

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        return CheckTrait(string.Empty, new TraitGateContext(null, profile, null, playTimes), protoManager, out reason);
    }

    public bool CheckTrait(string traitId,
        TraitGateContext ctx,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var names = string.Join(", ", Departments.Select(d =>
            protoManager.TryIndex(d, out var dept) ? Loc.GetString(dept.Name) : d.Id));
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-department-requirement",
            ("inverted", Inverted),
            ("departments", names)));

        if (ctx.JobId is null)
            return true;

        var inDepartment = Departments.Any(d =>
            protoManager.TryIndex(d, out var dept) && dept.Roles.Any(r => r.Id == ctx.JobId));
        return Inverted ? !inDepartment : inDepartment;
    }
}

/// <summary>
/// Requires the character to have (or, inverted, not have) at least one of a list of traits.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterTraitRequirement : JobRequirement, ITraitGateRequirement
{
    [DataField(required: true)]
    public List<ProtoId<TraitPrototype>> Traits = new();

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        return CheckTrait(string.Empty, new TraitGateContext(null, profile, null, playTimes), protoManager, out reason);
    }

    public bool CheckTrait(string traitId,
        TraitGateContext ctx,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var names = string.Join(", ", Traits.Select(t =>
            protoManager.TryIndex(t, out var proto) ? Loc.GetString(proto.Name) : t.Id));
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-trait-requirement",
            ("inverted", Inverted),
            ("traits", names)));

        if (ctx.SelectedTraits is null)
            return true;

        var has = Traits.Any(t => ctx.SelectedTraits.Contains(t.Id));
        return Inverted ? !has : has;
    }
}

/// <summary>
/// Requires the character's SPECIAL stat to be at least Min (EE CharacterSpecialRequirement, e.g. Pack Mule needs 8 Strength).
/// Reads the stats picked on the character profile.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterSpecialRequirement : JobRequirement, ITraitGateRequirement
{
    [DataField(required: true)]
    public SpecialStat Stat;

    [DataField]
    public int Min;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        return CheckTrait(string.Empty, new TraitGateContext(null, profile, null, playTimes), protoManager, out reason);
    }

    public bool CheckTrait(string traitId,
        TraitGateContext ctx,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-special-requirement",
            ("inverted", Inverted),
            ("stat", Stat.ToString()),
            ("min", Min)));

        if (ctx.Profile is null)
            return true;

        var value = ctx.Profile.Special.Get(Stat);
        var meets = value >= Min;
        return Inverted ? !meets : meets;
    }
}

/// <summary>
/// Caps how many traits of one CharacterItemGroupPrototype (for example one accent) may be selected at once
/// (EE CharacterItemGroupRequirement). The trait itself does not count against its own group.
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterItemGroupRequirement : JobRequirement, ITraitGateRequirement
{
    [DataField(required: true)]
    public ProtoId<CharacterItemGroupPrototype> Group;

    public override bool Check(IEntityManager entManager,
        IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile,
        IReadOnlyDictionary<string, TimeSpan> playTimes,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        return CheckTrait(string.Empty, new TraitGateContext(null, profile, null, playTimes), protoManager, out reason);
    }

    public bool CheckTrait(string traitId,
        TraitGateContext ctx,
        IPrototypeManager protoManager,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        var known = protoManager.TryIndex(Group, out var group);
        var max = known ? group!.MaxItems : 0;
        reason = FormattedMessage.FromMarkupPermissive(Loc.GetString("character-item-group-requirement",
            ("inverted", Inverted),
            ("group", Group.Id),
            ("max", max)));

        if (ctx.SelectedTraits is null || !known)
            return true;

        var others = group!.Items.Count(i => i.Id != traitId && ctx.SelectedTraits.Contains(i.Id));
        var withinCap = others < group.MaxItems;
        return Inverted ? !withinCap : withinCap;
    }
}
