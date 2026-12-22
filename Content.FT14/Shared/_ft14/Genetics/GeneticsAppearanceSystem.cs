// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - genetics appearance on Wizden's organ-based visual body. EE kept skin/eye colour,
// sex and markings on HumanoidAppearanceComponent; Wizden keeps them on the visual organs
// (VisualOrganComponent.Profile / VisualOrganMarkingsComponent) and HumanoidProfileComponent.

using System.Linq;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Genetics;

public sealed partial class GeneticsAppearanceSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private HumanoidProfileSystem _profile = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    /// <summary>The body's current organ profile (skin, eyes, sex), or null if it has no visual organs.</summary>
    public OrganProfileData? GetProfile(EntityUid mob)
    {
        foreach (var organ in _body.EnumerateOrgans<VisualOrganComponent>(mob))
            return organ.Comp2.Profile;
        return null;
    }

    /// <summary>Changes skin and/or eye colour on every visual organ, keeping the rest of the profile.</summary>
    public bool TrySetColors(EntityUid mob, Color? skin, Color? eyes)
    {
        if (GetProfile(mob) is not { } profile)
            return false;

        if (skin is { } newSkin)
            profile.SkinColor = newSkin;
        if (eyes is { } newEyes)
            profile.EyeColor = newEyes;

        _visualBody.ApplyProfile(mob, profile);
        return true;
    }

    public void SetSexAndGender(EntityUid mob, Sex? sex, Gender? gender)
    {
        if (sex is { } newSex && GetProfile(mob) is { } profile)
        {
            profile.Sex = newSex;
            _visualBody.ApplyProfile(mob, profile);
        }

        _profile.SetSexAndGender(mob, sex, gender);
    }

    public bool HasMarking(EntityUid mob, ProtoId<MarkingPrototype> id)
    {
        foreach (var organ in _body.EnumerateOrgans<VisualOrganMarkingsComponent>(mob))
        {
            if (organ.Comp2.Markings.Values.Any(list => list.Any(m => m.MarkingId == id)))
                return true;
        }
        return false;
    }

    /// <summary>Adds a marking to whichever organ carries its layer. Returns false if no organ can hold it.</summary>
    public bool TryAddMarking(EntityUid mob, ProtoId<MarkingPrototype> id)
    {
        if (!_proto.TryIndex(id, out var markingProto) || HasMarking(mob, id))
            return false;

        var layer = markingProto.BodyPart;
        foreach (var organ in _body.EnumerateOrgans<VisualOrganMarkingsComponent>(mob))
        {
            var markingData = organ.Comp2.MarkingData;
            if (organ.Comp1.Category is not { } category || !markingData.Layers.Contains(layer))
                continue;

            var current = organ.Comp2.Markings;
            var existing = current.TryGetValue(layer, out var list) ? list : [];
            var updated = new List<Marking>(existing) { new(id, markingProto.Sprites.Count) };

            _visualBody.ApplyMarkings(mob, new()
            {
                [category] = new() { [layer] = updated },
            });
            return true;
        }

        return false;
    }
}
