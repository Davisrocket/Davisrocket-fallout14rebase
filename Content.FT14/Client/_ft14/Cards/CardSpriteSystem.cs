// #Cythisiax Added - ported from fork Content.Client/_EstacaoPirata/Cards/CardSpriteSystem.cs; layer setters routed through SpriteSystem (Wizden Robust)
using System.Linq;
using Content.Shared._ft14.Cards.Stack;
using Robust.Client.GameObjects;

namespace Content.Client._ft14.Cards;

/// <summary>
/// Shared layer bookkeeping for card stacks, decks and hands on the client.
/// </summary>
public sealed partial class CardSpriteSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    /// <inheritdoc/>
    public override void Initialize() { }

    public bool TryAdjustLayerQuantity(Entity<SpriteComponent, CardStackComponent> uid, int? cardLimit = null)
    {
        var sprite = uid.Comp1;
        var stack = uid.Comp2;
        var cardCount = cardLimit == null ? stack.Cards.Count : Math.Min(stack.Cards.Count, cardLimit.Value);

        var layerCount = 0;
        //Gets the quantity of layers
        var relevantCards = stack.Cards.TakeLast(cardCount).ToList();
        foreach (var card in relevantCards)
        {
            if (!TryComp(card, out SpriteComponent? cardSprite))
                return false;

            layerCount += cardSprite.AllLayers.Count();
        }
        layerCount = int.Max(1, layerCount); // Frontier: you need one layer.
        //inserts Missing Layers
        if (sprite.AllLayers.Count() < layerCount)
            for (var i = sprite.AllLayers.Count(); i < layerCount; i++)
                _sprite.AddBlankLayer((uid.Owner, sprite), i);

        //Removes extra layers
        else if (sprite.AllLayers.Count() > layerCount)
            for (var i = sprite.AllLayers.Count() - 1; i >= layerCount; i--)
                _sprite.RemoveLayer((uid.Owner, sprite), i);

        return true;
    }

    public bool TryHandleLayerConfiguration(Entity<SpriteComponent, CardStackComponent> uid, int cardCount, Func<Entity<SpriteComponent>, int, int, bool> layerFunc)
    {
        var owner = uid.Owner;
        var sprite = uid.Comp1;
        var stack = uid.Comp2;

        // int = index of what card it is from
        List<(int, ISpriteLayer)> layers = [];

        var i = 0;
        var cards = stack.Cards.TakeLast(cardCount).ToList();
        foreach (var card in cards)
        {
            if (!TryComp(card, out SpriteComponent? cardSprite))
                return false;
            layers.AddRange(cardSprite.AllLayers.Select(layer => (i, layer)));
            i++;
        }

        var j = 0;
        foreach (var obj in layers)
        {
            var (cardIndex, layer) = obj;
            _sprite.LayerSetVisible(owner, j, true);
            _sprite.LayerSetTexture(owner, j, layer.Texture);
            _sprite.LayerSetRsi(owner, j, layer.ActualRsi, layer.RsiState);
            layerFunc.Invoke((owner, sprite), cardIndex, j);
            j++;
        }

        return true;
    }
}
