// #Cythisiax Added - gives each NPC mutant rank its own skin colour, eye colour and drawn size, see NpcLookComponent
using System.Numerics;
using Content.Shared._ft14.SuperMutant;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Preferences;
using Content.Shared.Sprite;

namespace Content.Server._ft14.SuperMutant;

public sealed partial class NpcLookSystem : EntitySystem
{
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SharedScaleVisualsSystem _scale = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Same pattern as RandomHumanoidAppearanceSystem: the component sits on the mob prototype after the body components,
        // so by the time this runs the organs and the default appearance exist.
        SubscribeLocalEvent<NpcLookComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<NpcLookComponent> ent, ref MapInitEvent args)
    {
        if (TryComp<HumanoidProfileComponent>(ent, out var humanoid)
            && (ent.Comp.SkinColor != null || ent.Comp.EyeColor != null))
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(humanoid.Species, humanoid.Sex);
            var appearance = profile.Appearance;

            if (ent.Comp.SkinColor is { } skin)
                appearance = appearance.WithSkinColor(skin);

            if (ent.Comp.EyeColor is { } eyes)
                appearance = appearance.WithEyeColor(eyes);

            _visualBody.ApplyProfileTo(ent.Owner, profile.WithCharacterAppearance(appearance));
        }

        if (ent.Comp.Scale != Vector2.One)
            _scale.SetSpriteScale(ent.Owner, ent.Comp.Scale);
    }
}
