// #Cythisiax Added - cursor icon while picking who to offer to, ported from the fork
using System.Numerics;
using Content.Shared._ft14.OfferItem;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Robust.Shared.Utility;

namespace Content.Client._ft14.OfferItem;

public sealed partial class OfferItemIndicatorOverlay : Overlay
{
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPlayerManager _player = default!;

    private readonly Texture _icon;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public OfferItemIndicatorOverlay()
    {
        IoCManager.InjectDependencies(this);

        _icon = _entMan.System<SpriteSystem>().Frame0(new SpriteSpecifier.Rsi(
            new ResPath("/Textures/_ft14/Interface/Misc/give_item.rsi"),
            "give_item"));
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _entMan.TryGetComponent(_player.LocalEntity, out OfferItemComponent? comp) &&
               comp.Item != null &&
               comp.Target == null;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var mouse = _input.MouseScreenPosition;
        if (_eye.PixelToMap(mouse).MapId != args.MapId)
            return;

        var uiScale = (args.ViewportControl as Control)?.UIScale ?? 1f;
        var size = _icon.Size * (Math.Min(uiScale, 1.25f) * 0.6f);
        var outline = size + new Vector2(7f, 7f);

        args.ScreenHandle.DrawTextureRect(_icon,
            UIBox2.FromDimensions(mouse.Position - size * 0.5f, size),
            Color.Black.WithAlpha(0.5f));
        args.ScreenHandle.DrawTextureRect(_icon,
            UIBox2.FromDimensions(mouse.Position - outline * 0.5f, outline),
            Color.White.WithAlpha(0.3f));
    }
}
