using Content.Client.Popups;
using Content.Client.UserInterface.Controls;
using Content.Shared.RCD;
using Content.Shared.RCD.Components;
using Content.Shared.RCD.Systems;
using Content.Shared.Maps; // #Cythisiax Added
using JetBrains.Annotations;
using Robust.Client.GameObjects; // #Cythisiax Added
using Robust.Client.UserInterface;
using Robust.Shared.Collections;
using Robust.Shared.Map; // #Cythisiax Added
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.RCD;

[UsedImplicitly]
public sealed partial class RCDMenuBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private ISharedPlayerManager _playerManager = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private RCDSystem _rcd = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!; // #Cythisiax Added

    private const string TopLevelActionCategory = "Main";

    private static readonly Dictionary<string, (string Tooltip, int Order, SpriteSpecifier Sprite)> PrototypesGroupingInfo
        = new()
        {
            ["WallsAndFlooring"] = ("rcd-component-walls-and-flooring", 0, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/walls_and_flooring.png"))),
            ["WindowsAndGrilles"] = ("rcd-component-windows-and-grilles", 1, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/windows_and_grilles.png"))),
            ["Airlocks"] = ("rcd-component-airlocks", 2, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/airlocks.png"))),
            ["Electrical"] = ("rcd-component-electrical", 3, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/multicoil.png"))),
            ["Lighting"] = ("rcd-component-lighting", 4, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/lighting.png"))),
            // #Cythisiax Added - fork categories, entries in a category missing here never showed in the menu
            ["TribalShelter"] = ("rcd-component-tribal-shelter", 5, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/walls_and_flooring.png"))),
            ["TribalFurnishings"] = ("rcd-component-tribal-furnishings", 6, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/computers_and_frames.png"))),
            ["TribalAgriculture"] = ("rcd-component-tribal-agriculture", 7, new SpriteSpecifier.Texture(new ResPath("/Textures/_ft14/Structures/Hydroponics/planterbox.rsi/icon.png"))),
            ["TribalLighting"] = ("rcd-component-tribal-lighting", 8, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/lighting.png"))),
            ["WastelandDoors"] = ("rcd-component-wasteland-doors", 9, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/airlocks.png"))),
            ["WastelandWallsAndFlooring"] = ("rcd-component-wasteland-walls-and-flooring", 10, new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Radial/RCD/walls_and_flooring.png"))),
        };

    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        if (!EntMan.TryGetComponent<RCDComponent>(Owner, out var rcd))
            return;

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.Track(Owner);
        var models = ConvertToButtons(rcd.ProtoId, rcd.AvailablePrototypes);
        _menu.SetButtons(models);

        _menu.OpenOverMouseScreenPosition();
    }

    private IEnumerable<RadialMenuOptionBase> ConvertToButtons(
        ProtoId<RCDPrototype>? selectedProtoId,
        HashSet<ProtoId<RCDPrototype>> prototypes
    )
    {
        var selectedId = selectedProtoId?.Id;
        Dictionary<string, List<RadialMenuOptionBase>> buttonsByCategory = new();
        ValueList<RadialMenuOptionBase> topLevelActions = new();
        foreach (var protoId in prototypes)
        {
            var prototype = _prototypeManager.Index(protoId);
            if (prototype.Category == TopLevelActionCategory)
            {
                var topLevelActionOption = new RadialMenuActionOption<RCDPrototype>(HandleMenuOptionClick, prototype)
                {
                    IconSpecifier = RadialMenuIconSpecifier.With(prototype.Sprite),
                    ToolTip = GetTooltip(prototype),
                    Order = prototype.MenuOrder,
                };
                topLevelActions.Add(topLevelActionOption);
                continue;
            }

            if (!PrototypesGroupingInfo.TryGetValue(prototype.Category, out var groupInfo))
                continue;

            if (!buttonsByCategory.TryGetValue(prototype.Category, out var list))
            {
                list = new List<RadialMenuOptionBase>();
                buttonsByCategory.Add(prototype.Category, list);
            }

            var isSelected = selectedId == prototype.ID;
            var actionOption = new RadialMenuActionOption<RCDPrototype>(HandleMenuOptionClick, prototype)
            {
                IconSpecifier = GetIcon(prototype), // #Cythisiax Edited
                ToolTip = GetTooltip(prototype),
                Order = prototype.MenuOrder,
                IsDisabled = isSelected,
                IsSelected = isSelected
            };
            list.Add(actionOption);
        }

        var models = new RadialMenuOptionBase[buttonsByCategory.Count + topLevelActions.Count];
        var i = 0;
        foreach (var (key, list) in buttonsByCategory)
        {
            var groupInfo = PrototypesGroupingInfo[key];
            models[i] = new RadialMenuNestedLayerOption(list)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(groupInfo.Sprite),
                ToolTip = Loc.GetString(groupInfo.Tooltip),
                Order = groupInfo.Order,
            };
            i++;
        }

        foreach (var action in topLevelActions)
        {
            models[i] = action;
            i++;
        }

        return models;
    }

    // #Cythisiax Added - the many wasteland entries share a few icons, so show what each one builds
    private RadialMenuIconSpecifier? GetIcon(RCDPrototype proto)
    {
        if (proto.Category is "WastelandDoors" or "WastelandWallsAndFlooring" && proto.Prototype != null)
        {
            if (proto.Mode == RcdMode.ConstructObject && _prototypeManager.HasIndex(new EntProtoId(proto.Prototype)))
                return RadialMenuIconSpecifier.With(new EntProtoId(proto.Prototype));

            // Tile textures with several variants are wide strips, those keep the generic icon
            if (proto.Mode == RcdMode.ConstructTile
                && _tileDefs.TryGetDefinition(proto.Prototype, out var tileDef)
                && tileDef is ContentTileDefinition { Sprite: { } tileSprite }
                && EntMan.System<SpriteSystem>().Frame0(new SpriteSpecifier.Texture(tileSprite)).Width <= 32)
            {
                return RadialMenuIconSpecifier.With(new SpriteSpecifier.Texture(tileSprite));
            }
        }

        return RadialMenuIconSpecifier.With(proto.Sprite);
    }

    private void HandleMenuOptionClick(RCDPrototype proto)
    {
        // A predicted message cannot be used here as the RCD UI is closed immediately
        // after this message is sent, which will stop the server from receiving it
        SendMessage(new RCDSystemMessage(proto.ID));


        if (_playerManager.LocalSession?.AttachedEntity == null)
            return;

        var rcdName = _rcd.GetPrototypeName(proto);

        var msg = Loc.GetString("rcd-component-change-mode", ("mode", rcdName));

        if (proto.Mode is RcdMode.ConstructTile or RcdMode.ConstructObject)
            msg = Loc.GetString("rcd-component-change-build-mode", ("name", rcdName));

        // Popup message
        _popup.PopupEntity(msg, Owner);
    }

    private string GetTooltip(RCDPrototype proto)
    {
        var tooltip = _rcd.GetPrototypeName(proto);
        tooltip = OopsConcat(char.ToUpper(tooltip[0]).ToString(), tooltip.Remove(0, 1));

        return tooltip;
    }

    private static string OopsConcat(string a, string b)
    {
        // This exists to prevent Roslyn being clever and compiling something that fails sandbox checks.
        return a + b;
    }
}
