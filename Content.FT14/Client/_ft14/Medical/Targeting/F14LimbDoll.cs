// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using System.Numerics;
using Content.Shared._ft14.Medical.Targeting;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Medical.Targeting;

/// <summary>A body drawn from one picture per zone, each coloured by how hurt that zone is.</summary>
[Virtual]
public class F14LimbDoll : Control
{
    private const string StatusPath = "/Textures/_ft14/Interface/Targeting/Status/";

    // Indexed by zone.
    private static readonly string[] Parts =
    [
        "head", "torso", "groin", "leftarm", "lefthand", "rightarm", "righthand", "leftleg", "leftfoot", "rightleg",
        "rightfoot",
    ];

    private readonly SpriteSystem _sprite;
    private readonly TextureRect[] _rects = new TextureRect[Parts.Length];
    private readonly F14LimbIntegrity?[] _shown = new F14LimbIntegrity?[Parts.Length];

    public F14LimbDoll(int size)
    {
        _sprite = IoCManager.Resolve<IEntityManager>().System<SpriteSystem>();

        for (var i = 0; i < _rects.Length; i++)
        {
            _rects[i] = new TextureRect
            {
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                SetSize = new Vector2(size, size),
            };
            AddChild(_rects[i]);
        }
    }

    public void SetStatus(Dictionary<F14TargetZone, F14LimbIntegrity> status)
    {
        for (var i = 0; i < _rects.Length; i++)
        {
            var level = status.GetValueOrDefault((F14TargetZone) i);
            if (_shown[i] == level)
                continue;

            _shown[i] = level;
            var state = $"{Parts[i]}_{(int) level}";
            _rects[i].Texture = _sprite.Frame0(new SpriteSpecifier.Rsi(new ResPath($"{StatusPath}{Parts[i]}.rsi"), state));
        }
    }
}
