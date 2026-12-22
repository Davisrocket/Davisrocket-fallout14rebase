// #Cythisiax Added - ported from fork Content.Client/_EstacaoPirata/Cards/Card/CardSystem.cs; sprite layer setters routed through SpriteSystem
using System.Linq;
using Content.Shared._ft14.Cards.Card;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Cards.Card;

/// <summary>
/// Keeps a card's sprite in step with its front/back face.
/// </summary>
public sealed partial class CardSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<CardComponent, ComponentStartup>(OnComponentStartupEvent);
        SubscribeNetworkEvent<CardFlipUpdatedEvent>(OnFlip);
    }

    private void OnComponentStartupEvent(EntityUid uid, CardComponent comp, ComponentStartup args)
    {
        if (!TryComp(uid, out SpriteComponent? spriteComponent))
            return;

        for (var i = 0; i < spriteComponent.AllLayers.Count(); i++)
        {
            if (!spriteComponent.TryGetLayer(i, out var layer) || layer.State.Name == null)
                continue;

            var rsi = layer.ActualRsi ?? spriteComponent.BaseRSI;
            if (rsi == null)
                continue;

            comp.FrontSprite.Add(new SpriteSpecifier.Rsi(rsi.Path, layer.State.Name));
        }

        comp.BackSprite ??= comp.FrontSprite;
        DirtyEntity(uid);
        UpdateSprite(uid, comp);
    }

    private void OnFlip(CardFlipUpdatedEvent args)
    {
        if (!TryComp(GetEntity(args.Card), out CardComponent? comp))
            return;
        UpdateSprite(GetEntity(args.Card), comp);
    }

    private void UpdateSprite(EntityUid uid, CardComponent comp)
    {
        var newSprite = comp.Flipped ? comp.BackSprite : comp.FrontSprite;

        if (!TryComp(uid, out SpriteComponent? spriteComponent))
            return;
        var layerCount = newSprite.Count();

        //inserts Missing Layers
        if (spriteComponent.AllLayers.Count() < layerCount)
            for (var i = spriteComponent.AllLayers.Count(); i < layerCount; i++)
                _sprite.AddBlankLayer((uid, spriteComponent), i);
        //Removes extra layers
        else if (spriteComponent.AllLayers.Count() > layerCount)
            for (var i = spriteComponent.AllLayers.Count() - 1; i >= layerCount; i--)
                _sprite.RemoveLayer((uid, spriteComponent), i);

        for (var i = 0; i < newSprite.Count; i++)
        {
            _sprite.LayerSetSprite(uid, i, newSprite[i]);
        }
    }
}
